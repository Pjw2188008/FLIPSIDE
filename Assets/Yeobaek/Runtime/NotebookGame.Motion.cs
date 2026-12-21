using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace Yeobaek
{
    // 전투 결과를 코루틴으로 재생하고 연출 중 중복 입력을 막는다.
    public sealed partial class NotebookGame
    {
        private IEnumerator BrowsePage()
        {
            InputLocked = true;
            yield return TurnPaper(view.PresentedSide, false);
            Unlock();
        }

        private IEnumerator PlayerMotion()
        {
            InputLocked = true;
            Flashes = Battle.Events.ToArray();
            var movement = Flashes.FirstOrDefault(e => e.Kind == "move");
            var flip = Flashes.FirstOrDefault(e => e.Kind == "flip");
            if (flip?.From is Cell from && view.CanTurnPage)
            {
                yield return TurnPaper(from.side, true);
                Unlock();
                yield break;
            }
            float duration = Flashes.Any(e => e.Kind is "boss" or "phase" or "clear") ? bannerTime :
                movement != null ? playerStep * movement.Tiles.Length :
                Flashes.Any(e => e.Kind == "flip") ? pageTurnTime :
                Flashes.Any(e => e.Kind == "roll") ? rollTime :
                Flashes.Any(e => e.Kind == "attack") ? Mathf.Max(attackTime, damageTime) : damageTime;
            yield return Animate(duration, movement);
            Unlock();
        }

        // 전투가 내보낸 결과를 프레임별로 복사해 다음 행동이 이전 연출의 이벤트를 덮어쓰지 않게 한다.
        private IEnumerator EnemyMotion()
        {
            InputLocked = true;
            var selectedBeforeTurn = Battle.Player;
            foreach (var frame in Battle.EnemyTurn())
            {
                // 판정은 순서대로 유지하고, 표시할 사건이 없는 단순 대기만 건너뛴다.
                if (!InPractice && frame.Kind == "wait" && Battle.Events.Count == 0) continue;
                Frame = frame;
                Flashes = Battle.Events.ToArray();
                float duration = frame.Kind switch
                {
                    "impact" when !InPractice && Flashes.Length == 1 && Flashes[0].Kind == "evade" => framePause,
                    "move" => enemyStep, "flip" => pageTurnTime, "attack" => attackTime,
                    "impact" or "guard" or "settle" or "summon" => damageTime, _ => framePause
                };
                yield return Animate(duration, null);
            }
            Frame = null;
            if (Battle.Player != selectedBeforeTurn) ViewedSide = Battle.Player.At.side;
            if (GuideStep == FirstBattleGuide.Step.EndTurn && Battle.Phase == Phase.Battle)
            {
                Battle.InjectPracticeDraft(3, 4, guide.FlipDie, 2, 5, 5);
                guide.TurnFinished();
            }
            Flashes = Battle.Events.ToArray();
            if (Flashes.Length > 0) yield return Animate(Flashes.Any(e => e.Kind is "phase" or "clear") ? bannerTime : rollTime, null);
            Unlock();
        }

        private IEnumerator Animate(float duration, BattleEvent movement)
        {
            var profile = view.Presentation;
            bool enhanced = profile != null && profile.enhanced;
            var attack = Flashes.FirstOrDefault(e => e.Kind == "attack");
            bool attacking = Frame?.Kind == "attack" || attack != null;
            bool text = Flashes.Any(e => e.Kind is "damage" or "heal" or "shield" or "absorb");
            bool strong = enhanced && (Frame?.Enemy?.Boss == true && Frame.Kind is "attack" or "impact" ||
                Flashes.Any(e => e.Kind == "damage" && e.Amount >= profile.strongDamage));
            float contact = 0;
            if (enhanced)
            {
                if (attacking)
                {
                    float speed = Mathf.Max(.5f, profile.attackSpeed);
                    contact = (Frame?.Style ?? attack?.Detail) == "projectile" ? .035f + profile.projectileSeconds / speed : .11f / speed;
                    duration = Mathf.Max(contact + .09f, duration / speed);
                }
                if (text) duration = Mathf.Max(duration, (attack == null ? 0 : contact) + profile.damageTextSeconds);
                if (profile.erase && Flashes.Any(e => e.Kind is "erase" or "knockout" or "boss"))
                    duration = Mathf.Max(duration, (attack == null ? 0 : contact) + profile.eraseSeconds * profile.bossEraseScale);
            }
            Refresh();
            view.StartAnimation(Frame, Flashes, contact, strong);
            audioPlayer.PlayBattle(Frame, Flashes);
            bool impactPlayed = false;
            for (float elapsed = 0; elapsed < duration;)
            {
                while (PauseOpen || SettingsOpen) yield return null;
                if (!impactPlayed && elapsed >= (attack == null ? 0 : contact) && text)
                {
                    impactPlayed = true;
                    if (enhanced) audioPlayer.PlayImpact(Flashes);
                    if (strong && profile.strongImpacts && profile.hitStopSeconds > 0 && Flashes.Any(e => e.Kind == "damage"))
                    {
                        view.Animate(Frame, movement, elapsed, duration, strong, contact);
                        for (float hold = 0; hold < profile.hitStopSeconds;)
                        {
                            yield return null;
                            if (!PauseOpen && !SettingsOpen) hold += Time.unscaledDeltaTime * Speed * presentationSpeed;
                        }
                        while (PauseOpen || SettingsOpen) yield return null;
                    }
                }
                view.Animate(Frame, movement, elapsed, duration, strong, contact);
                yield return null;
                if (!PauseOpen && !SettingsOpen) elapsed += Time.unscaledDeltaTime * Speed * presentationSpeed;
            }
            while (PauseOpen || SettingsOpen) yield return null;
            view.Animate(Frame, movement, duration, duration, strong, contact);
        }

        // 열람과 실제 면 이동이 같은 페이지 전환을 사용한다. 전투 효과를 함께 재생할지는 호출자가 정한다.
        private IEnumerator TurnPaper(int fromSide, bool withEffects)
        {
            while (PauseOpen || SettingsOpen) yield return null;
            yield return new WaitForEndOfFrame();
            while (PauseOpen || SettingsOpen) yield return null;
            bool captured = view.CapturePage(fromSide);
            if (!captured && withEffects)
            {
                yield return Animate(pageTurnTime, null);
                yield break;
            }
            Refresh();
            if (!captured) yield break;
            audioPlayer.PlayPageFlip();
            float duration = Mathf.Max(.01f, view.Presentation.turnSeconds);
            if (withEffects)
            {
                view.StartAnimation(null, Flashes, 0, false);
                audioPlayer.PlayImpact(Flashes);
            }
            for (float elapsed = 0; elapsed < duration;)
            {
                while (PauseOpen || SettingsOpen) yield return null;
                view.AnimatePage(elapsed / duration);
                if (withEffects) view.Animate(null, null, elapsed, duration, false, 0);
                yield return null;
                if (!PauseOpen && !SettingsOpen) elapsed += Time.unscaledDeltaTime * Speed * presentationSpeed;
            }
            while (PauseOpen || SettingsOpen) yield return null;
            view.FinishPage();
        }

        // 연출용 상태를 비우고 입력을 다시 받은 뒤 최신 전투 상태로 화면을 갱신한다.
        private void Unlock()
        {
            Flashes = Array.Empty<BattleEvent>();
            InputLocked = false;
            if (Battle.Phase is Phase.Won or Phase.Lost) PersistCampaign();
            if (Battle.Phase == Phase.Lost) audioPlayer.PlayDefeat();
            view.ClearEffects();
            Refresh();
        }
    }
}
