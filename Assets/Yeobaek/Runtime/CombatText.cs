using System.Collections.Generic;
using L = Yeobaek.GameLanguage;

namespace Yeobaek
{
    public static class CombatText
    {
        public static string Condition((DieCondition kind, int face) condition) => condition.kind switch
        {
            DieCondition.AtLeast => L.Format("{0} 이상", condition.face),
            DieCondition.AtMost => L.Format("{0} 이하", condition.face),
            DieCondition.Exact => L.Format("정확히 {0}", condition.face),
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

        private static string Stat(string label, string value) => $"{L.Text(label)} {value}";
        private static string Change(int basis, int total) => total == basis ? $"{basis}" :
            total > basis ? $"{basis} + {total - basis}" : $"{total}";

        public static string[] CardTiles(Battle battle, Card card, ActionPreview action = null, Hit hit = null, int otherHits = 0)
        {
            bool live = action != null && (action.Die > 0 || action.Free);
            bool pierce = action?.Pierce == true;
            var parts = new List<string>();
            void Add(string label, int basis, int total, EffectBonus boosted)
            {
                bool improves = !pierce && card.boostEffect == boosted && card.boostValue > 0;
                if (basis == 0 && total == 0 && !improves) return;
                string value = live ? Change(basis, total) : improves ? $"{basis} + {card.boostValue}" : $"{basis}";
                if (!live && improves && basis == 0) value = $"+{card.boostValue}";
                parts.Add(Stat(label, value));
            }

            int damage = pierce ? card.pierceDamage : card.damage;
            bool scales = pierce ? card.pierceDamageBoost == DamageBoost.DieFace :
                card.boostEffect == EffectBonus.Damage && card.damageBoost == DamageBoost.DieFace;
            bool hasFixedBoost = pierce ? card.pierceBoost > 0 : card.boostEffect == EffectBonus.Damage && card.boostValue > 0;
            if (damage > 0 || action?.Damage > 0 || scales || hasFixedBoost)
            {
                if (live) parts.Add(Stat("피해", Change(damage, hit?.Total ?? action.Damage)));
                else if (scales) parts.Add(Stat("피해", $"{damage} + {L.Text("눈금")}"));
                else if (pierce && hasFixedBoost) parts.Add(Stat("피해", $"{damage} + {card.pierceBoost}"));
                else Add("피해", damage, damage, EffectBonus.Damage);
            }

            if (hit != null)
            {
                parts.Add(Stat("체력", $"{hit.Enemy.Hp} → {hit.Enemy.Hp - hit.Lost}"));
                if (hit.Absorbed > 0) parts.Add(Stat("보호막", $"{hit.Enemy.Shield} → {hit.Enemy.Shield - hit.Absorbed}"));
                if (otherHits > 0) parts.Add(L.Format("외 {0}명", otherHits));
                return parts.ToArray();
            }

            if (card.action == CardAction.Move)
            {
                if (action?.FreeMove == true) parts.Add(Stat("무료 이동", action.MaxDistance.ToString()));
                else Add("이동", card.distance, action?.MaxDistance ?? card.distance, EffectBonus.Distance);
            }
            if (card.Cross) parts.Add(L.Text(action?.FreeFlip == true ? "무료 전환" : card.id == "swap" ? "자리 교환" : "양면 전환"));
            Add("보호막", card.shield, action?.Shield ?? card.shield, EffectBonus.Shield);
            Add("회복", card.heal, action?.Heal ?? card.heal, EffectBonus.Heal);
            Add("반격", card.counterDamage, action?.Counter ?? card.counterDamage, EffectBonus.Counter);
            Add("밀치기", card.push, action?.Push ?? card.push, EffectBonus.Push);
            if (card.action == CardAction.Erase || card.action == CardAction.Attack && card.range > 1)
                Add("사거리", card.range, action?.RangeLimit ?? card.range, EffectBonus.Range);

            if (card.action == CardAction.Reroll) Add("재굴림", 1, action?.Rolls ?? 1, EffectBonus.ExtraRoll);
            if (card.action == CardAction.Adjust) Add("눈금 수정", card.adjust,
                card.adjust + (action?.Boosted == true ? card.boostValue : 0), EffectBonus.Adjust);
            if (card.action == CardAction.Invert) Add("반전 대상", 1, 1 + (action?.ExtraTargets ?? 0), EffectBonus.ExtraTarget);
            if (card.lowHpBonus > 0) parts.Add(L.Format("반피 이하 +{0}", card.lowHpBonus));
            if (card.afterFlipBonus > 0) parts.Add(L.Format("전환 후 +{0}", card.afterFlipBonus));
            if (card.usesPerBattle > 0) parts.Add(L.Format("전투당 {0}회", card.usesPerBattle));
            if (action?.Free != true) parts.Add($"{(action?.Boosted == true ? "◆" : "◇")} {Condition(battle.BoostCondition(card))}");
            return parts.ToArray();
        }

        public static string AugmentDescription(Augment a) => a.effect switch
        {
            AugmentEffect.AttackDamage => L.Text("공격 카드로 주는 피해가 늘어납니다."),
            AugmentEffect.HighDieDamage => L.Format("눈금 {0}으로 공격하면 추가 피해를 줍니다.", a.threshold),
            AugmentEffect.FirstAttack => L.Text("매 턴 첫 공격이 추가 피해를 줍니다."),
            AugmentEffect.LowHpDamage => L.Format("체력이 {0}% 이하인 적에게 추가 피해를 줍니다.", a.threshold),
            AugmentEffect.MaxHealth => L.Text("최대 체력이 늘고 현재 체력도 같은 만큼 오릅니다."),
            AugmentEffect.GuardShield => L.Text("방어 카드가 보호막을 더 많이 줍니다."),
            AugmentEffect.StartShield => L.Text("매 턴을 보호막을 얻은 상태로 시작합니다."),
            AugmentEffect.VictoryHeal => L.Text("전투에서 승리하면 체력을 회복합니다."),
            AugmentEffect.MoveDistance => L.Text("이동 카드로 더 멀리 갈 수 있습니다."),
            AugmentEffect.LowDieMove => L.Format("눈금 {0} 이하로 기본 이동 카드를 쓰면 더 멀리 갑니다.", a.threshold),
            AugmentEffect.MoveShield => L.Text("이동 카드를 쓰면 보호막을 얻습니다."),
            AugmentEffect.AfterMoveDamage => L.Text("이동한 턴의 다음 공격이 추가 피해를 줍니다."),
            AugmentEffect.AfterFlipDamage => L.Text("전환한 턴의 다음 공격이 추가 피해를 줍니다."),
            AugmentEffect.FlipShield => L.Text("반대 면으로 전환하면 보호막을 얻습니다."),
            AugmentEffect.CrossDamage => L.Text("반대 면의 적을 공격하면 추가 피해를 줍니다."),
            AugmentEffect.FreeFlip => L.Text("매 턴 첫 카드 전환에 주사위를 쓰지 않아도 됩니다."),
            AugmentEffect.LuckShift or AugmentEffect.GoldShift => L.Text("매 턴 해당 눈금의 주사위 하나를 바꿀 수 있습니다."),
            AugmentEffect.FirstTurnDie => L.Text("전투 첫 턴에 더 많이 굴리고 더 많이 고릅니다."),
            AugmentEffect.PeriodicDie => L.Format("전투 중 {0}턴마다 더 많이 굴리고 더 많이 고릅니다.", a.threshold),
            _ => L.Text(a.description)
        };

        public static string[] AugmentTiles(Augment a, Rules rules)
        {
            string value = $"+{a.value}";
            return a.effect switch
            {
                AugmentEffect.AttackDamage or AugmentEffect.HighDieDamage or AugmentEffect.FirstAttack or AugmentEffect.LowHpDamage
                    or AugmentEffect.AfterMoveDamage or AugmentEffect.AfterFlipDamage or AugmentEffect.CrossDamage => new[] { Stat("피해", value) },
                AugmentEffect.MaxHealth => new[] { Stat("최대 체력", value), Stat("체력", value) },
                AugmentEffect.GuardShield or AugmentEffect.StartShield or AugmentEffect.MoveShield or AugmentEffect.FlipShield =>
                    new[] { Stat("보호막", value) },
                AugmentEffect.VictoryHeal => new[] { Stat("회복", value) },
                AugmentEffect.MoveDistance or AugmentEffect.LowDieMove => new[] { Stat("이동", value) },
                AugmentEffect.FreeFlip => new[] { L.Text("무료 전환") },
                AugmentEffect.LuckShift or AugmentEffect.GoldShift => new[] { Stat("눈금", $"{a.threshold} → {a.value}") },
                AugmentEffect.FirstTurnDie or AugmentEffect.PeriodicDie => new[]
                {
                    Stat("굴림", $"+{a.value * rules.extraDiceRolled}"),
                    Stat("선택", $"+{a.value * rules.extraDiceKept}")
                },
                _ => new[] { L.Text(a.description) }
            };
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
