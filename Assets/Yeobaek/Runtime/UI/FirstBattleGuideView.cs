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
        [Serializable] private class Page { public string heading; [TextArea(3, 6)] public string instructions; }
        [SerializeField] private Page[] pages;

        public void Connect(Action finishGuide)
        {
            instructions.fontSizeMin = instructions.fontSize * .8f;
            instructions.fontSizeMax = instructions.fontSize;
            finish.onClick.AddListener(() => finishGuide());
        }

        public void Render(FirstBattleGuide.Step step, bool canContinue)
        {
            int index = (int)step - 1;
            bool shown = index >= 0 && index < pages.Length;
            gameObject.SetActive(shown);
            var highlight = shown && index < focusFrames.Length ? focusFrames[index] : null;
            foreach (var frame in focusFrames)
                if (frame != null) frame.SetActive(frame == highlight);
            if (!shown) return;
            progress.text = GameLanguage.Format("필수 연습   {0} / {1}", index + 1, pages.Length);
            heading.text = GameLanguage.Text(pages[index].heading);
            instructions.enableAutoSizing = GameLanguage.English;
            instructions.text = GameLanguage.Text(pages[index].instructions);
            finish.gameObject.SetActive(step == FirstBattleGuide.Step.Ready);
            finish.interactable = canContinue;
        }
    }
}
