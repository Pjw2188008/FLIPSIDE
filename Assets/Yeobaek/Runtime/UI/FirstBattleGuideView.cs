using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yeobaek
{
    public sealed class FirstBattleGuideView : MonoBehaviour
    {
        [SerializeField] private TMP_Text progress, heading, instructions;
        [SerializeField] private Button finish;
        [SerializeField] private GameObject[] focusFrames;
        [SerializeField] private GameObject freeMoveFocus;
        [SerializeField, TextArea(3, 6)] private string freeMoveInstructions;
        [Serializable] private class Page { public string heading; [TextArea(3, 6)] public string instructions; }
        [SerializeField] private Page[] pages;

        public void Connect(Action finishGuide)
        {
            instructions.fontSizeMin = instructions.fontSize * .8f;
            instructions.fontSizeMax = instructions.fontSize;
            finish.onClick.AddListener(() => finishGuide());
        }

        public void Render(FirstBattleGuide guide, bool canContinue, bool showExercise)
        {
            var step = guide.Current;
            int index = (int)step - 1;
            bool shown = showExercise && index >= 0 && index < pages.Length;
            gameObject.SetActive(shown);
            bool freeMove = shown && step == FirstBattleGuide.Step.Move && guide.FreeMovePractice;
            var highlight = shown && index < focusFrames.Length ? focusFrames[index] : null;
            foreach (var frame in focusFrames)
                if (frame != null) frame.SetActive(!freeMove && frame == highlight);
            if (freeMove) freeMoveFocus.SetActive(true);
            if (!shown) return;
            int offset = guide.AdjustmentPractice && index > 0 ? 1 : 0;
            int position = step == FirstBattleGuide.Step.Adjust ? 2 : index + 1 + offset;
            int total = pages.Length - (guide.AdjustmentPractice ? 0 : 1);
            progress.text = GameLanguage.Format("필수 연습   {0} / {1}", position, total);
            heading.text = GameLanguage.Text(pages[index].heading);
            instructions.enableAutoSizing = GameLanguage.English;
            instructions.text = GameLanguage.Text(freeMove ? freeMoveInstructions : pages[index].instructions);
            finish.gameObject.SetActive(step == FirstBattleGuide.Step.Ready);
            finish.interactable = canContinue;
        }
    }
}
