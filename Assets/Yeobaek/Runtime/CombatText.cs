using System.Collections.Generic;
using L = Yeobaek.GameLanguage;

namespace Yeobaek
{
    public static class CombatText
    {
        public static string Condition(Card card) => card.boostCondition switch
        {
            DieCondition.AtLeast => L.Format("{0} 이상", card.boostFace),
            DieCondition.AtMost => L.Format("{0} 이하", card.boostFace),
            DieCondition.Exact => L.Format("정확히 {0}", card.boostFace),
            DieCondition.Even => L.Text("짝수"),
            DieCondition.Odd => L.Text("홀수"),
            _ => L.Text("모든 숫자")
        };

        public static string Base(Card card, bool pierce = false)
        {
            var parts = new List<string>();
            switch (card.action)
            {
                case CardAction.Move: parts.Add(L.Format("이동 {0}칸", card.distance)); break;
                case CardAction.Flip: parts.Add(L.Text(card.id == "swap" ? "자리 교환" : "양면 전환")); break;
                case CardAction.Reroll: parts.Add(L.Text("재굴림")); break;
                case CardAction.Invert: parts.Add(L.Text("다른 눈금 반전")); break;
                case CardAction.Adjust: parts.Add(L.Format("다른 눈금 +{0}", card.adjust)); break;
                case CardAction.Erase: parts.Add(L.Format("지우기 사거리 {0}", card.range)); break;
            }
            if (pierce || card.damage > 0) parts.Add(L.Format("피해 {0}", pierce ? card.pierceDamage : card.damage));
            if (card.action == CardAction.Attack && card.range > 1) parts.Add(L.Format("사거리 {0}", card.range));
            if (card.shield > 0) parts.Add(L.Format("보호막 {0}", card.shield));
            if (card.heal > 0) parts.Add(L.Format("회복 {0}", card.heal));
            if (card.counterDamage > 0) parts.Add(L.Format("반격 {0}", card.counterDamage));
            if (card.push > 0) parts.Add(L.Format("밀치기 {0}칸", card.push));
            return string.Join(" · ", parts);
        }

        public static string Bonus(Card card, bool pierce = false)
        {
            bool byFace = pierce ? card.pierceDamageBoost == DamageBoost.DieFace :
                card.boostEffect == EffectBonus.Damage && card.damageBoost == DamageBoost.DieFace;
            if (byFace) return L.Text("사용한 눈금만큼 추가 피해");
            string key = pierce ? "피해 +{0}" : card.boostEffect switch
            {
                EffectBonus.Distance => "이동 +{0}칸",
                EffectBonus.Shield => "보호막 +{0}",
                EffectBonus.Heal => "회복 +{0}",
                EffectBonus.Push => "밀치기 +{0}칸",
                EffectBonus.Counter => "반격 +{0}",
                EffectBonus.ExtraRoll => "굴림 +{0}회 · 하나 선택",
                EffectBonus.Adjust => "수정량 +{0}",
                EffectBonus.ExtraTarget => "선택 대상 +{0}",
                EffectBonus.Range => "사거리 +{0}",
                _ => "피해 +{0}"
            };
            return L.Format(key, pierce ? card.pierceBoost : card.boostValue);
        }

        public static string Result(ActionPreview action)
        {
            var card = action.Card;
            if (action.Die == 0 && !action.Free) return L.Text(card.description);
            var parts = new List<string>
            {
                action.Free ? L.Text(action.FreeMove ? "무료 이동" : "무료 전환") : L.Format("눈금 {0}", action.Die)
            };
            if (card.action == CardAction.Move) parts.Add(L.Format("최대 {0}칸", action.MaxDistance));
            if (card.action == CardAction.Attack || action.Damage > 0) parts.Add(L.Format("피해 {0}", action.Damage));
            if ((card.action is CardAction.Move or CardAction.Flip or CardAction.Guard) && (action.Shield > 0 || card.action == CardAction.Guard))
                parts.Add(L.Format("보호막 +{0}", action.Shield));
            if (card.action == CardAction.Heal) parts.Add(L.Format("회복 {0}", action.Heal));
            if (action.Counter > 0) parts.Add(L.Format("반격 {0}", action.Counter));
            if (action.Push > 0) parts.Add(L.Format("밀치기 {0}칸", action.Push));
            if (card.action == CardAction.Erase) parts.Add(L.Format("지우기 사거리 {0}", action.RangeLimit));
            if (card.action == CardAction.Reroll) parts.Add(L.Format("굴림 {0}회", action.Rolls));
            if (action.Boosted) parts.Add(L.Text("◆ 강화 적용"));
            return string.Join(" · ", parts);
        }

        public static string AugmentSummary(Augment a, Rules rules) => a.effect switch
        {
            AugmentEffect.AttackDamage => L.Format("공격 카드 피해 +{0}", a.value),
            AugmentEffect.HighDieDamage => L.Format("주사위 {0} 사용 시 피해 +{1}", a.threshold, a.value),
            AugmentEffect.FirstAttack => L.Format("매 턴 첫 공격 피해 +{0}", a.value),
            AugmentEffect.LowHpDamage => L.Format("체력 {0}% 이하인 적에게 피해 +{1}", a.threshold, a.value),
            AugmentEffect.MaxHealth => L.Format("최대 체력 및 현재 체력 +{0}", a.value),
            AugmentEffect.GuardShield => L.Format("방어 카드 보호막 +{0}", a.value),
            AugmentEffect.StartShield => L.Format("매 턴 시작 시 보호막 {0}", a.value),
            AugmentEffect.VictoryHeal => L.Format("전투 승리 시 체력 {0} 회복", a.value),
            AugmentEffect.MoveDistance => L.Format("이동 카드 거리 +{0}", a.value),
            AugmentEffect.LowDieMove => L.Format("기본 이동에 {0} 이하 사용 시 거리 +{1}", a.threshold, a.value),
            AugmentEffect.MoveShield => L.Format("이동 카드 사용 시 보호막 {0}", a.value),
            AugmentEffect.AfterMoveDamage => L.Format("이동 후 이번 턴 다음 공격 피해 +{0}", a.value),
            AugmentEffect.AfterFlipDamage => L.Format("전환 후 이번 턴 다음 공격 피해 +{0}", a.value),
            AugmentEffect.FlipShield => L.Format("전환 시 보호막 {0}", a.value),
            AugmentEffect.CrossDamage => L.Format("반대 면의 적에게 피해 +{0}", a.value),
            AugmentEffect.LuckShift or AugmentEffect.GoldShift => L.Format("매 턴 주사위 {0} 하나를 {1}(으)로 변경 가능", a.threshold, a.value),
            AugmentEffect.FirstTurnDie => L.Format("전투 첫 턴 · 굴림 +{0}, 선택 +{1}", a.value * rules.extraDiceRolled, a.value * rules.extraDiceKept),
            AugmentEffect.PeriodicDie => L.Format("{0}턴마다 · 굴림 +{1}, 선택 +{2}", a.threshold, a.value * rules.extraDiceRolled, a.value * rules.extraDiceKept),
            _ => L.Text(a.description)
        };
    }
}
