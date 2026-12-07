using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yeobaek
{
    public sealed class FirstBattleGuideView : MonoBehaviour
    {
        [SerializeField] private TMP_Text progress, heading, instructions;
        [SerializeField] private Button skip;
        [SerializeField] private GameObject[] focusFrames;
        [Serializable] private class Page { public string heading; [TextArea(3, 6)] public string instructions; }
        [SerializeField] private Page[] pages;

        public void Connect(Action skipGuide) => skip.onClick.AddListener(() => skipGuide());

        public void Render(FirstBattleGuide.Step step, bool canSkip)
        {
            int index = (int)step - 1;
            bool shown = index >= 0 && index < pages.Length;
            gameObject.SetActive(shown);
            for (int i = 0; i < focusFrames.Length; i++)
                if (focusFrames[i] != null) focusFrames[i].SetActive(shown && i == index);
            if (!shown) return;
            progress.text = $"조작 연습   {index + 1} / {pages.Length}";
            heading.text = pages[index].heading;
            instructions.text = pages[index].instructions;
            skip.interactable = canSkip;
        }
    }
}
