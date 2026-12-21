using System.Linq;
using L = Yeobaek.GameLanguage;

namespace Yeobaek
{
    // 전투 규칙의 수치와 조건을 카드·증강에 표시할 문구로 바꾼다.
    public static class CombatText
    {
        public static string Condition((DieCondition kind, int face) condition) => condition.kind switch
        {
            DieCondition.AtLeast => L.Format("{0} 이상", condition.face),
            DieCondition.AtMost => L.Format("{0} 이하", condition.face),
            DieCondition.Exact => L.Format("{0}만", condition.face),
            DieCondition.Even => L.Text("짝수"),
            DieCondition.Odd => L.Text("홀수"),
            _ => L.Text("모두")
        };

        public static string BoostTrigger((DieCondition kind, int face) condition) => condition.kind switch
        {
            DieCondition.AtLeast => L.Format("주사위 {0} 이상", condition.face),
            DieCondition.AtMost => L.Format("주사위 {0} 이하", condition.face),
            DieCondition.Exact => L.Format("주사위 {0}만", condition.face),
            DieCondition.Odd => L.Text("홀수 주사위"),
            DieCondition.Even => L.Text("짝수 주사위"),
            _ => L.Text("모든 눈금")
        };

        public static string CardActionText(Card card, bool pierce)
        {
            if (pierce)
                return L.Text("반대 면의 같은 좌표나 그 상하좌우에 있는 적 1명을 공격합니다.");
            string sentence = card.id switch
            {
                "attack" => L.Text("인접한 적 1명을 공격합니다. 양면 관통으로 전환할 수 있습니다."),
                "pierce" => L.Text("반대 면의 같은 좌표에 있는 적을 공격합니다."),
                "push" => L.Format("인접한 적 1명을 공격하고 최대 {0}칸 밀어냅니다.", card.push),
                "finish" => L.Format("인접한 적 1명을 공격합니다. 적의 체력이 절반 이하면 피해 +{0}.", card.lowHpBonus),
                "shadow" => L.Format("인접한 적 1명을 공격합니다. 이번 턴에 면을 뒤집었으면 피해 +{0}.", card.afterFlipBonus),
                "spin" => L.Text("주변 여덟 칸의 적을 모두 공격합니다."),
                "ink" => L.Text("양쪽 면의 상하좌우에 있는 적을 모두 공격합니다."),
                "slash" => L.Text("한 방향의 막히지 않은 직선 위 적을 모두 공격합니다."),
                "rush" => L.Text("막히지 않은 직선 경로로 이동합니다."),
                "leap" => L.Text("장애물을 넘어 사거리 안의 빈칸으로 이동합니다."),
                "pursue" => L.Text("같은 면에서 적에게 인접한 빈칸으로 이동합니다."),
                "dodge" => L.Text("빈칸까지 이동하고 보호막을 얻습니다."),
                "counter" => L.Text("이번 턴 처음 받는 인접 공격에 반격합니다."),
                "swap" => L.Text("반대 면의 같은 좌표에 있는 적을 공격하고 자리를 바꿉니다. 보스는 제외됩니다."),
                "sideLeap" => L.Text("반대 면의 같은 좌표 또는 그 상하좌우의 빈칸으로 이동합니다."),
                "escape" => L.Text("반대 면의 같은 좌표로 이동하고 보호막을 얻습니다."),
                _ => card.action switch
                {
                    CardAction.Attack when card.range > 1 => L.Text("장애물에 가리지 않은 사거리 내 적 1명을 공격합니다."),
                    CardAction.Attack => L.Text("인접한 적 1명을 공격합니다."),
                    CardAction.Move => L.Text("빈칸까지 경로를 따라 이동합니다."),
                    CardAction.Guard => L.Text("자신에게 보호막을 씌웁니다."),
                    CardAction.Flip => L.Text("반대 면의 같은 좌표로 이동합니다."),
                    CardAction.Heal => L.Text("자신의 체력을 회복합니다."),
                    CardAction.Reroll => L.Text("쓴 주사위를 다시 굴려 돌려받습니다."),
                    CardAction.Adjust => L.Text("다른 미사용 주사위 하나의 눈금을 올립니다. 최대 6."),
                    CardAction.Invert => L.Text("다른 미사용 주사위를 7에서 현재 눈금을 뺀 값으로 바꿉니다."),
                    CardAction.Erase => L.Text("사거리 안에서 경로가 막히지 않은 지울 수 있는 장애물을 없앱니다."),
                    _ => L.Text(card.description)
                }
            };
            if (card.precisionMaxFace > 0 && card.shieldBypass > 0)
                sentence += " " + L.Format("{0} 이하: 보호막 {1} 무시.", card.precisionMaxFace, card.shieldBypass);
            if (card.echoFace > 0 && card.echoDamage > 0)
                sentence += " " + L.Format("눈금 {0}: 반대 면 같은 범위에 피해 {1}.", card.echoFace, card.echoDamage);
            return card.usesPerBattle > 0 ? $"{sentence} {L.Format("전투당 {0}회", card.usesPerBattle)}" : sentence;
        }

        private static string Stat(string label, string value) => $"{L.Text(label)} {value}";

        // 보상 화면에는 발동에 직접 쓰이는 카드만 예시로 표시한다. 상시 효과는 따로 추천하지 않는다.
        private static bool PairsWith(Card card, Augment augment) => augment.effect switch
        {
            AugmentEffect.GuardShield => card.type == "guard" && card.shield > 0,
            AugmentEffect.LowDieMove => card.id == "move",
            AugmentEffect.MoveDistance or AugmentEffect.MoveShield or AugmentEffect.AfterMoveDamage =>
                card.action == CardAction.Move,
            AugmentEffect.FlipShield or AugmentEffect.FreeFlip or AugmentEffect.AfterFlipDamage =>
                card.Cross || (augment.effect == AugmentEffect.AfterFlipDamage && card.afterFlipBonus > 0),
            AugmentEffect.CrossDamage => card.pierceDamage > 0 || card.id is "ink" or "pierce" ||
                (card.Cross && card.boostEffect == EffectBonus.Damage && card.boostValue > 0),
            AugmentEffect.AttackDamage or AugmentEffect.FirstAttack or AugmentEffect.LowHpDamage
                or AugmentEffect.HighDieDamage => card.action == CardAction.Attack,
            _ => false
        };

        public static string RewardLinks(Battle battle, string id)
        {
            bool card = battle.RewardType == "card";
            var rules = battle.Rules;
            var links = card
                ? battle.Augments.Select(rules.Augment).Where(a => PairsWith(rules.Card(id), a))
                    .Select(a => L.Text(a.name))
                : battle.Party.SelectMany(ally => ally.Loadout).Distinct().Select(rules.Card)
                    .Where(c => PairsWith(c, rules.Augment(id))).Select(c => L.Text(c.name));
            var names = string.Join(" · ", links.Take(2));
            return names.Length == 0 ? "" : L.Format(card ? "연계 증강 · {0}" : "연계 장착 카드 · {0}", names);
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
            AugmentEffect.AfterMoveDamage => a.crossAssistDamage > 0
                ? L.Format("이동 후 첫 공격. 대상의 반대 면 {0}칸 안에 아군이 있으면 협공.", a.crossAssistRange)
                : L.Text("이동한 턴의 다음 공격이 추가 피해를 줍니다."),
            AugmentEffect.AfterFlipDamage => L.Text("전환한 턴의 다음 공격이 추가 피해를 줍니다."),
            AugmentEffect.FlipShield => L.Text("반대 면으로 전환하면 보호막을 얻습니다."),
            AugmentEffect.CrossDamage => a.echoDamage > 0
                ? L.Text("반대 면 공격이 같은 좌표의 적에게도 한 번 번집니다.") : L.Text("반대 면의 적을 공격하면 추가 피해를 줍니다."),
            AugmentEffect.FreeFlip => L.Text("매 턴 첫 카드 전환에 주사위를 쓰지 않아도 됩니다."),
            AugmentEffect.LuckShift or AugmentEffect.GoldShift => L.Text("매 턴 해당 눈금의 주사위 하나를 바꿀 수 있습니다."),
            AugmentEffect.FirstTurnDie => L.Text("전투 첫 턴에 더 많이 굴리고 더 많이 고릅니다."),
            AugmentEffect.PeriodicDie => L.Format("전투 중 {0}턴마다 더 많이 굴리고 더 많이 고릅니다.", a.threshold),
            _ => L.Text(a.description)
        };

        public static string[] AugmentTiles(Augment a, Rules rules)
        {
            string value = $"+{a.value}";
            if (a.attackShield > 0)
            {
                var damage = Stat("피해", value);
                var shield = Stat("보호막", $"+{a.attackShield}");
                return a.echoDamage > 0 ? new[] { damage, shield, Stat("반향", a.echoDamage.ToString()) }
                    : new[] { damage, shield };
            }
            return a.effect switch
            {
                AugmentEffect.CrossDamage when a.echoDamage > 0 => new[] { Stat("피해", value), Stat("반향", a.echoDamage.ToString()) },
                AugmentEffect.AfterMoveDamage when a.crossAssistDamage > 0 => new[] { Stat("피해", value), L.Format("협공 +{0}", a.crossAssistDamage) },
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

        public static string AugmentSummary(Augment a, Rules rules) => Summary(a, rules) +
            (a.attackShield > 0 ? " · " + L.Format("공격당 보호막 +{0} (최댓값만 적용)", a.attackShield) : "");

        private static string Summary(Augment a, Rules rules) => a.effect switch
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
            AugmentEffect.AfterMoveDamage => L.Format("이동 후 이번 턴 다음 공격 피해 +{0}", a.value) +
                (a.crossAssistDamage > 0 ? " · " + L.Format("협공 +{0}", a.crossAssistDamage) : ""),
            AugmentEffect.AfterFlipDamage => L.Format("전환 후 이번 턴 다음 공격 피해 +{0}", a.value),
            AugmentEffect.FlipShield => L.Format("전환 시 보호막 {0}", a.value),
            AugmentEffect.CrossDamage => L.Format("반대 면의 적에게 피해 +{0}", a.value) +
                (a.echoDamage > 0 ? " · " + L.Format("반향 피해 {0}", a.echoDamage) : ""),
            AugmentEffect.LuckShift or AugmentEffect.GoldShift => L.Format("매 턴 주사위 {0} 하나를 {1}(으)로 변경 가능", a.threshold, a.value),
            AugmentEffect.FirstTurnDie => L.Format("전투 첫 턴 · 굴림 +{0}, 선택 +{1}", a.value * rules.extraDiceRolled, a.value * rules.extraDiceKept),
            AugmentEffect.PeriodicDie => L.Format("{0}턴마다 · 굴림 +{1}, 선택 +{2}", a.threshold, a.value * rules.extraDiceRolled, a.value * rules.extraDiceKept),
            _ => L.Text(a.description)
        };
    }
}
