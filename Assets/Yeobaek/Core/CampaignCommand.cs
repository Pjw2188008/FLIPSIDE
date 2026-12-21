using System;

namespace Yeobaek
{
    // 확정된 행동만 기록한다. 같은 시작 시드에서 실행하면 보상과 난수 소비 순서도 복원된다.
    public enum CampaignCommandKind
    {
        Draft, SelectAlly, Adjust, Shift, Reroll, Card, Tear, EndTurn, Reward, Equip, NextPage, Recruit
    }

    [Serializable]
    public sealed class CampaignCommand
    {
        public CampaignCommandKind kind;
        public string id;
        public int first, second;
        public bool pierce, freeMove, freeFlip;
        public int[] indices;

        public bool Apply(Battle battle) => kind switch
        {
            CampaignCommandKind.Draft => battle.ConfirmDice(indices),
            CampaignCommandKind.SelectAlly => battle.SelectAlly(first),
            CampaignCommandKind.Adjust => battle.AdjustDie(first, second),
            CampaignCommandKind.Shift => battle.ShiftDie((AugmentEffect)second, first),
            CampaignCommandKind.Reroll => battle.ChooseReroll(first),
            CampaignCommandKind.Card => battle.Use(id, first, second, pierce, freeMove, freeFlip, indices),
            CampaignCommandKind.Tear => battle.Tear(),
            CampaignCommandKind.EndTurn => battle.EndTurn(),
            CampaignCommandKind.Reward => battle.ChooseReward(id),
            CampaignCommandKind.Equip => battle.ToggleCard(id),
            CampaignCommandKind.NextPage => battle.NextStage(),
            CampaignCommandKind.Recruit => battle.Recruit(id),
            _ => false
        };
    }
}
