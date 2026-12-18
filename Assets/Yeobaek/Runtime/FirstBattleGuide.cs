namespace Yeobaek
{
    // 첫 전투에서 허용할 행동과 다음 연습 단계로 넘어가는 조건을 관리한다.
    public sealed class FirstBattleGuide
    {
        public const string CompletedKey = "FLIPSIDE.Tutorial.CoreTraining.v2";
        public enum Step { None, Move, Attack, Guard, EndTurn, InspectBack, Pierce, Flip, Threat, Ready, Adjust }
        public Step Current { get; private set; }
        public bool Active => Current != Step.None;
        public Cell MoveDestination { get; private set; }

        public bool FreeMovePractice { get; private set; }
        public bool AdjustmentPractice { get; private set; }
        public int FlipDie { get; private set; }
        private int attackDie;

        public void Begin(Cell start, TacticalRules tactics)
        {
            FreeMovePractice = tactics.freeMove && tactics.freeMoveDistance > 0;
            AdjustmentPractice = tactics.AdjustmentLimit > 0;
            attackDie = AdjustmentPractice ? 1 + tactics.AdjustmentStep : 2;
            FlipDie = 1;
            MoveDestination = start.Offset(0, -1);
            Current = Step.Move;
        }

        public bool AllowsCard(string id) => Current switch
        {
            Step.None => true,
            Step.Move => id == "move",
            Step.Attack or Step.Pierce => id == "attack",
            Step.Guard => id == "guard",
            Step.Flip => id == "flip",
            _ => false
        };

        public int RequiredDie => Current switch
        {
            Step.Move => FreeMovePractice ? 0 : 4,
            Step.Adjust => 1,
            Step.Attack => attackDie,
            Step.Pierce => 2,
            Step.Guard => 6,
            Step.Flip => FlipDie,
            _ => 0
        };

        public bool AllowsAction(ActionPreview action, Target target)
        {
            if (!Active) return true;
            if (action == null || !AllowsCard(action.Card.id) || action.Die != RequiredDie) return false;
            return Current switch
            {
                Step.Move => action.FreeMove == FreeMovePractice && target?.At == MoveDestination,
                Step.Attack => !action.Pierce && target?.Hits?.Count > 0,
                Step.Pierce => action.Pierce && target?.Hits?.Count > 0,
                _ => true
            };
        }

        public void ActionExecuted()
        {
            Current = Current switch
            {
                Step.Move => AdjustmentPractice ? Step.Adjust : Step.Attack, Step.Attack => Step.Guard, Step.Guard => Step.EndTurn,
                Step.Pierce => Step.Flip, Step.Flip => Step.Threat, _ => Current
            };
        }

        public void Adjusted() { if (Current == Step.Adjust) Current = Step.Attack; }
        public void TurnFinished() { if (Current == Step.EndTurn) Current = Step.InspectBack; }
        public void Inspected(int side) { if (Current == Step.InspectBack && side == 1) Current = Step.Pierce; }
        public void InspectedEnemy() { if (Current == Step.Threat) Current = Step.Ready; }
        public void Reset() => Current = Step.None;
    }
}
