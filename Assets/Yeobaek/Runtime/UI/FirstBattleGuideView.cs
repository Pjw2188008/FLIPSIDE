using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using L = Yeobaek.GameLanguage;

namespace Yeobaek
{
    // 튜토리얼의 진행도, 현재 지시문, 보충 설명과 완료 버튼을 표시한다.
    public sealed class FirstBattleGuideView : MonoBehaviour
    {
        [SerializeField] private TMP_Text progress, heading, instructions;
        [SerializeField] private Button finish;
        [SerializeField] private TutorialSpotlight spotlight;
        [Serializable] private class Page { public string heading; [TextArea] public string instructions; }
        [SerializeField] private Page draft;
        [SerializeField] private Page[] pages;
        public Button Finish => finish;

        public void Connect(Action finishGuide) => finish.onClick.AddListener(() => finishGuide());

        public void Hide()
        {
            spotlight.Focus(null);
            gameObject.SetActive(false);
        }

        public void Show(NotebookGame game, Component control, string action)
        {
            var guide = game.Guide;
            bool rolling = game.Battle.DraftPending;
            int index = (int)guide.Current - 1;
            int adjust = guide.AdjustmentPractice ? 1 : 0;
            int position = guide.Current switch
            {
                FirstBattleGuide.Step.Move => rolling ? 1 : 2,
                FirstBattleGuide.Step.Adjust => 3,
                FirstBattleGuide.Step.InspectBack when rolling => 6 + adjust,
                _ => index + 2 + adjust + (index >= (int)FirstBattleGuide.Step.InspectBack - 1 ? 1 : 0)
            };
            var page = rolling ? draft : pages[index];
            gameObject.SetActive(true);
            progress.text = $"{position:00} / {pages.Length + 1 + adjust}   {L.Text(page.heading)}";
            heading.text = action;
            instructions.text = L.Text(rolling || !game.Settings.InstantActions ? page.instructions : guide.Current switch
            {
                FirstBattleGuide.Step.Move => "칸을 누르면 바로\n이동합니다.",
                FirstBattleGuide.Step.Attack => "옆 칸의 적을 누르면\n바로 공격합니다.",
                FirstBattleGuide.Step.Guard => "카드를 누르면 바로\n보호막을 얻습니다.",
                _ => page.instructions
            });
            bool ready = guide.Current == FirstBattleGuide.Step.Ready;
            finish.gameObject.SetActive(ready);
            finish.interactable = ready && game.CanAct;
            spotlight.Focus(control);
        }

        private void OnDisable() => spotlight.Focus(null);
    }
}
