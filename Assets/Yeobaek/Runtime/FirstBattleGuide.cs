namespace Yeobaek
{
    public sealed class FirstBattleGuide
    {
        public const string CompletedKey = "FLIPSIDE.Tutorial.CoreTraining.v2";
        public enum Step { None, Move, Attack, Guard, EndTurn, InspectBack, Pierce, Flip, Threat, Ready }
        public Step Current { get; private set; }
        public bool Active => Current != Step.None;
        public Cell MoveDestination { get; private set; }

        public void Begin(Cell start)
        {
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
            Step.Move => 4,
            Step.Attack or Step.Pierce => 2,
            Step.Guard or Step.Flip => 3,
            _ => 0
        };

        public bool AllowsAction(ActionPreview action, Target target)
        {
            if (!Active) return true;
            if (action == null || !AllowsCard(action.Card.id) || action.Die != RequiredDie) return false;
            return Current switch
            {
                Step.Move => target?.At == MoveDestination,
                Step.Attack => !action.Pierce && target?.Hits?.Count > 0,
                Step.Pierce => action.Pierce && target?.Hits?.Count > 0,
                _ => true
            };
        }

        public void ActionExecuted()
        {
            Current = Current switch
            {
                Step.Move => Step.Attack, Step.Attack => Step.Guard, Step.Guard => Step.EndTurn,
                Step.Pierce => Step.Flip, Step.Flip => Step.Threat, _ => Current
            };
        }

        public void TurnFinished() { if (Current == Step.EndTurn) Current = Step.InspectBack; }
        public void Inspected(int side) { if (Current == Step.InspectBack && side == 1) Current = Step.Pierce; }
        public void InspectedEnemy() { if (Current == Step.Threat) Current = Step.Ready; }
        public void Reset() => Current = Step.None;
    }
}
