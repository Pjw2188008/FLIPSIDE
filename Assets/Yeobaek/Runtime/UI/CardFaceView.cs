using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using L = Yeobaek.GameLanguage;

namespace Yeobaek
{
    // 전투와 보상·장착 화면에서 카드 수치와 강화 조건을 같은 형식으로 표시한다.
    public sealed class CardFaceView : MonoBehaviour
    {
        public enum Effect { Damage, Shield, Move, Heal, Range, Pierce, Flip, Push, Die, Counter }

        [Serializable] private class EffectStyle { public Sprite icon; public Color ink; }
        [Serializable] private class StatSlot { public Image icon; public TMP_Text value; public LayoutElement width; }
        [SerializeField] private EffectStyle[] styles;
        [SerializeField] private StatSlot[] stats;
        [SerializeField] private TMP_Text condition, bonus, status;
        [SerializeField] private Image surface, boostPaper;
        [SerializeField] private Color normalInk, neutralPaper;
        [SerializeField] private Color defaultSurface, usedSurface, usedBoostPaper;

        public void Present(Battle state, Card card, ActionPreview action, Hit hit,
            string label, bool used)
        {
            surface.color = used ? usedSurface : defaultSurface;
            condition.text = CombatText.Condition(state.BoostCondition(card));
            var enhancement = Enhancement(card, action?.Pierce == true);
            // 조건을 만족한 눈금은 전투와 같은 계산값으로 표시하고, 선택 전에는 강화 규칙을 남긴다.
            bool damage = enhancement.kind is Effect.Damage or Effect.Pierce;
            int extra = damage && action?.Boosted == true && action.Die > 0
                ? card.BonusDamage(action.Die, action.Pierce) : 0;
            bonus.text = Format(enhancement.kind, extra > 0 ? $"+{extra}" : enhancement.value);
            status.text = label;
            condition.color = bonus.color = normalInk;
            boostPaper.color = used ? usedBoostPaper : neutralPaper;
            var values = Summary(state, card, action, hit);
            for (int i = 0; i < stats.Length; i++)
            {
                var slot = stats[i];
                slot.value.transform.parent.gameObject.SetActive(i < values.Count);
                if (i >= values.Count) continue;
                var value = values[i];
                var style = styles[(int)value.kind];
                slot.icon.sprite = style.icon;
                slot.icon.color = slot.value.color = style.ink;
                var text = Format(value.kind, value.value);
                if (slot.value.text != text)
                {
                    slot.value.text = text;
                    slot.width.preferredWidth = Mathf.Ceil(slot.value.GetPreferredValues(text).x) - slot.value.rectTransform.sizeDelta.x;
                }
            }
        }

        public static string Brief(Battle battle, Card card, bool pierce)
        {
            var basis = pierce ? battle.CardEffects(card, 0, pierce: true) : null;
            var values = Summary(battle, card, basis, null);
            var baseLine = string.Join(" · ", values.Select(value => Format(value.kind, value.value)));
            var sentence = CombatText.CardActionText(card, pierce);
            var enhancement = Enhancement(card, pierce);
            bool scales = pierce ? card.pierceDamageBoost == DamageBoost.DieFace :
                card.boostEffect == EffectBonus.Damage && card.damageBoost == DamageBoost.DieFace;
            var half = (pierce ? card.pierceDamageBoost : card.damageBoost) == DamageBoost.HalfDieFace;
            var boost = half ? L.Text("피해 +눈금 절반(반올림)") : scales ? L.Text("눈금만큼 추가 피해") : Format(enhancement.kind, enhancement.value);
            if (!scales && !L.English && enhancement.kind is Effect.Move or Effect.Push or Effect.Range)
                boost += "칸";
            var condition = CombatText.BoostTrigger(battle.BoostCondition(card));
            if (battle.EnablesFollowUp(card))
            {
                var attack = battle.FollowUpCard(battle.Player);
                if (attack != null)
                {
                    var name = L.Text(battle.Rules.Card(attack).name);
                    boost += L.English ? $" · {name} +1 use (once/turn)" : $" · {name} +1회 (턴당 1번)";
                }
            }
            return $"<b>{L.Text(card.name)}</b>\n{baseLine}\n{sentence}\n{condition}: {boost}";
        }

        private static string Format(Effect effect, string value)
        {
            if (string.IsNullOrEmpty(value) || effect == Effect.Flip) return value;
            string word = effect switch
            {
                Effect.Damage or Effect.Pierce => "피해",
                Effect.Shield => "보호막",
                Effect.Move => "이동",
                Effect.Heal => "회복",
                Effect.Range => "사거리",
                Effect.Push => "밀치기",
                Effect.Counter => "반격",
                _ => ""
            };
            if ((effect is Effect.Damage or Effect.Pierce) && value.StartsWith("+")) return L.Text(word) + value;
            if (L.English && effect == Effect.Shield) return $"Block {value}";
            if (L.English && effect == Effect.Counter) return $"Ctr {value}";
            if (L.English && effect == Effect.Range) return $"Rng {value}";
            return word.Length == 0 ? value : $"{L.Text(word)} {value}";
        }

        private static List<(Effect kind, string value)> Summary(Battle state, Card data, ActionPreview action, Hit hit)
        {
            var values = new List<(Effect, string)>();
            bool live = action != null && (action.Die > 0 || action.Free);
            bool pierce = action?.Pierce == true;
            void Number(Effect effect, int basis, int actual)
            {
                if (basis > 0 || actual > 0) values.Add((effect, (live ? actual : basis).ToString()));
            }
            if (data.action == CardAction.Move) Number(Effect.Move, data.distance, action?.MaxDistance ?? data.distance);
            if (data.Cross) values.Add((Effect.Flip, L.Text(data.id == "swap" ? "교환" : "전환")));
            int damage = pierce ? data.pierceDamage : data.damage;
            if (data.action == CardAction.Attack || hit != null || action?.Damage > 0)
                Number(pierce || data.id is "ink" or "pierce" ? Effect.Pierce : Effect.Damage, damage, hit?.Total ?? action?.Damage ?? damage);
            if (data.push > 0) Number(Effect.Push, data.push, action?.Push ?? data.push);
            Number(Effect.Shield, data.shield, action?.Shield ?? data.shield);
            Number(Effect.Heal, data.heal, action?.Heal ?? data.heal);
            Number(Effect.Counter, data.counterDamage, action?.Counter ?? data.counterDamage);
            if (data.action == CardAction.Erase || data.action == CardAction.Attack && data.range > 1)
                Number(Effect.Range, data.range, action?.RangeLimit ?? data.range);
            if (data.action == CardAction.Reroll)
                values.Add((Effect.Die, L.Format("굴림 {0}", live ? action.Rolls : 1)));
            if (data.action == CardAction.Adjust)
            {
                var option = action?.Options.FirstOrDefault(o => o.Die >= 0);
                int value = option == null ? data.adjust : option.Value - state.Dice[option.Die];
                values.Add((Effect.Die, L.Format("수정 +{0}", value)));
            }
            if (data.action == CardAction.Invert) values.Add((Effect.Die, L.Format("반전 {0}", 1 + (live ? action.ExtraTargets : 0))));
            return values;
        }

        private static (Effect kind, string value) Enhancement(Card data, bool pierce)
        {
            if ((pierce ? data.pierceDamageBoost : data.damageBoost) == DamageBoost.HalfDieFace)
                return (pierce || data.id is "pierce" or "ink" ? Effect.Pierce : Effect.Damage, L.Text("+눈금/2"));
            if (pierce) return (Effect.Pierce, data.pierceDamageBoost == DamageBoost.DieFace ? L.Text("+눈금") : $"+{data.pierceBoost}");
            string amount = $"+{data.boostValue}";
            return data.boostEffect switch
            {
                EffectBonus.Distance => (Effect.Move, amount),
                EffectBonus.Shield => (Effect.Shield, amount),
                EffectBonus.Heal => (Effect.Heal, amount),
                EffectBonus.Push => (Effect.Push, amount),
                EffectBonus.Counter => (Effect.Counter, amount),
                EffectBonus.Range => (Effect.Range, amount),
                EffectBonus.ExtraRoll => (Effect.Die, L.Format("굴림 +{0}", data.boostValue)),
                EffectBonus.Adjust => (Effect.Die, L.Format("수정 +{0}", data.boostValue)),
                EffectBonus.ExtraTarget => (Effect.Die, L.Format("대상 +{0}", data.boostValue)),
                _ => (data.id is "pierce" or "ink" ? Effect.Pierce : Effect.Damage,
                    data.damageBoost == DamageBoost.DieFace ? L.Text("+눈금") : amount)
            };
        }
    }
}
