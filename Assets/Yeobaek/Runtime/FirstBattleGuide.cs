using UnityEngine;

namespace Yeobaek
{
    public sealed class FirstBattleGuide
    {
        public const string CompletedKey = "FLIPSIDE.Tutorial.Seen";
        public enum Step { None, Die, Card, Target, Apply, EndTurn, Threat }
        private bool active, usedAction, finishedTurn;

        public void Begin(bool force)
        {
            active = force || PlayerPrefs.GetInt(CompletedKey, 0) == 0;
            usedAction = finishedTurn = false;
        }

        public Step GetStep(int die, ActionPreview preview, bool canApply)
        {
            if (!active) return Step.None;
            if (finishedTurn) return Step.Threat;
            if (usedAction) return Step.EndTurn;
            if (die < 0) return Step.Die;
            if (preview == null || preview.Reason.Length > 0) return Step.Card;
            return canApply ? Step.Apply : Step.Target;
        }

        public void ActionExecuted() => usedAction = true;
        public void TurnFinished() { if (usedAction) finishedTurn = true; }

        public void Finish()
        {
            if (!active) return;
            active = false;
            PlayerPrefs.SetInt(CompletedKey, 1);
            PlayerPrefs.Save();
        }

        public bool CheckThreat()
        {
            if (!active || !finishedTurn) return false;
            Finish();
            return true;
        }

        public void ResetRun() => active = false;
    }
}
