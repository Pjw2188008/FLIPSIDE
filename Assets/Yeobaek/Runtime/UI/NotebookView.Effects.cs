using System;
using System.Linq;
using UnityEngine;
using L = Yeobaek.GameLanguage;

namespace Yeobaek
{
    // 전투 이벤트를 각 면의 유닛 동작과 잉크 효과로 변환한다.
    public sealed partial class NotebookView
    {
        // 이미 판정이 끝난 이벤트를 각 면의 표시 좌표로 변환한다. 이 과정에서 추가 피해를 적용하지 않는다.
        public void StartAnimation(TurnFrame frame, BattleEvent[] events, float contact, bool strong)
        {
            var profile = presentation;
            bool enhanced = profile != null && profile.enhanced;
            var attack = events.FirstOrDefault(e => e.Kind == "attack");
            Cell? source = frame?.Enemy?.At ?? attack?.From;
            float impact = attack == null ? 0 : contact;
            foreach (var board in new[] { page.main, page.mini })
            {
                board.ClearEffects();
                if (enhanced) board.QueueWipes(profile, impact, events.Any(e => e.Kind == "boss"));
                if (frame?.Kind == "attack")
                {
                    if (enhanced && profile.attackMotion) board.QueueLunge(frame.Enemy.Id, frame.From, frame.At, frame.Style == "projectile");
                    else board.Pulse(frame.Enemy.Id, game.Speed);
                    AttackEffects(board, frame.Style, frame.From, frame.At, frame.Tiles, contact, strong);
                }
                if (frame?.Kind == "guard" && frame.At is Cell guard) board.DrawEffect("guard", guard, null, game.Speed);
                if (frame?.Kind == "flip" && frame.At is Cell destination) board.DrawEffect("flip", destination, null, game.Speed);
                foreach (var e in events)
                {
                    if (e.Kind == "attack")
                    {
                        if (enhanced && profile.attackMotion)
                            board.QueueLunge(game.Battle.Player.Id, e.From, e.At, e.Detail == "projectile");
                        AttackEffects(board, e.Detail, e.From, e.At, e.Tiles, contact, strong);
                    }
                    else if (e.Kind == "echo" && e.Tiles != null)
                    {
                        foreach (var q in e.Tiles) board.DrawEffect("pierce", q, null, game.Speed, delay: contact);
                    }
                    else if (e.At is Cell at)
                    {
                        string label = e.Kind switch
                        {
                            "damage" => $"-{e.Amount}", "heal" => $"+{e.Amount}", "shield" => $"◇ +{e.Amount}",
                            "absorb" => $"◇ -{e.Amount}", "evade" => L.Text("회피"), _ => null
                        };
                        string effect = e.Kind is "summon" or "pageLink" ? "flip" : e.Kind;
                        bool number = label != null && e.Amount > 0;
                        float delay = number || e.Kind == "erase" ? impact : 0;
                        board.DrawEffect(effect, at, label, game.Speed, delay: delay,
                            duration: enhanced && number ? profile.damageTextSeconds : 0,
                            textScale: enhanced && number ? profile.damageTextScale : 1, mapKind: e.Detail);
                        if (!enhanced) continue;
                        if ((e.Kind is "damage" or "absorb") && profile.reactions) board.QueueReaction(at, source, impact);
                        if (e.Kind is "damage" or "absorb" or "heal" or "shield")
                        {
                            var kind = e.Kind == "heal" ? PaperFlecks.Style.Healing :
                                e.Kind is "shield" or "absorb" ? PaperFlecks.Style.Shield : PaperFlecks.Style.Graphite;
                            var ink = e.Kind == "heal" ? profile.heal : kind == PaperFlecks.Style.Shield ? profile.guard : profile.graphite;
                            board.DrawPaper(profile, at, kind, ink, strong, impact, profile.damageTextSeconds);
                        }
                        if (e.Kind == "buff") board.DrawPaper(profile, at, PaperFlecks.Style.Up, profile.guard, false, 0, profile.damageTextSeconds);
                        if (e.Kind == "mapEffect")
                        {
                            var kind = e.Detail == nameof(MapEffectKind.Tear) ? PaperFlecks.Style.Tear :
                                PaperFlecks.Style.ReverseInk;
                            board.DrawPaper(profile, at, kind, kind == PaperFlecks.Style.Tear ? profile.paper : profile.reverseInk,
                                strong, 0, profile.eraseSeconds);
                        }
                    }
                    else if (enhanced && e.Kind == "augment")
                        board.DrawPaper(profile, game.Battle.Player.At, PaperFlecks.Style.Up, profile.guard, false, 0, profile.damageTextSeconds);
                }
                if (enhanced && events.Any(e => e.Kind == "roll"))
                    foreach (var rule in game.Battle.BossLocks)
                        foreach (var ally in game.Battle.LivingAllies.Where(ally => ally.At.side == rule.side))
                            board.DrawPaper(profile, ally.At, PaperFlecks.Style.Down, profile.graphite, false, 0, profile.damageTextSeconds);
            }
            if (events.Any(e => e.Kind == "roll"))
                foreach (var die in dice.Where(d => d.gameObject.activeSelf)) die.Roll(game.Speed);
            if (events.Any(e => e.Kind == "flip") && (paperTurn == null || !paperTurn.gameObject.activeSelf) &&
                page.animator != null && page.animator.isActiveAndEnabled && page.animator.runtimeAnimatorController != null)
            {
                page.animator.speed = game.Speed;
                page.animator.Play("Pulse", 0, 0);
            }
        }

        private void AttackEffects(BattleBoardView board, string style, Cell? from, Cell? at, Cell[] tiles, float contact, bool strong)
        {
            if (tiles == null) return;
            var profile = presentation;
            bool enhanced = profile != null && profile.enhanced;
            if (style == "projectile" && at.HasValue)
            {
                float flight = enhanced ? profile.projectileSeconds / Mathf.Max(.5f, profile.attackSpeed) : 0;
                float launch = enhanced ? Mathf.Max(0, contact - flight) : 0;
                board.DrawEffect("projectile", at.Value, null, game.Speed, from, launch, flight);
                if (enhanced)
                    for (int i = 1; i <= 2; i++)
                        board.DrawEffect("projectile", at.Value, null, game.Speed, from, launch + i * .025f, flight, alpha: .36f / i);
            }
            foreach (var q in tiles)
            {
                bool crosses = from.HasValue && from.Value.side != q.side;
                string effect = style == "projectile" ? "melee" : crosses ? "pierce" : style;
                if (enhanced || style != "projectile") board.DrawEffect(effect, q, null, game.Speed, delay: contact);
                if (!enhanced) continue;
                if (crosses && profile.inkOnReverse)
                {
                    var kind = game.Battle.Layer(MapEffectKind.Fold) != null ? PaperFlecks.Style.Fold : PaperFlecks.Style.ReverseInk;
                    board.DrawPaper(profile, q, kind, profile.reverseInk, strong, contact, profile.damageTextSeconds);
                    board.DrawPaper(profile, q.Reverse, PaperFlecks.Style.Pencil, profile.reverseInk, false, contact, profile.flashSeconds);
                }
                else if (style != "projectile")
                    board.DrawPaper(profile, q, PaperFlecks.Style.Pencil, profile.graphite, strong, contact, profile.flashSeconds);
            }
        }

        public void Animate(TurnFrame frame, BattleEvent movement, float elapsed, float duration, bool strong, float contact)
        {
            float progress = Mathf.Clamp01(elapsed / duration);
            foreach (var board in new[] { page.main, page.mini })
            {
                if (frame?.Kind == "move" && frame.From is Cell from && frame.At is Cell at)
                    board.AnimateMove(frame.Enemy.Id, from, new[] { at }, progress);
                else if (movement?.Kind == "move" && movement.From is Cell start)
                    board.AnimateMove(game.Battle.Player.Id, start, movement.Tiles, progress);
                board.AnimateEffects(elapsed, duration, presentation, strong, contact);
            }
        }

        public void ClearEffects() { FinishPage(); page.main.ClearEffects(); page.mini.ClearEffects(); }
    }
}
