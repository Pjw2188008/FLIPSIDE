using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yeobaek
{
    // 일시정지 메뉴와 나가기 확인 창의 버튼 상태를 관리한다.
    public sealed class PauseMenuView : MonoBehaviour
    {
        [SerializeField] private GameObject actions, confirmation;
        [SerializeField] private Button resume, settings, title, quit, confirm, cancel;
        [SerializeField] private TMP_Text question;
        private NotebookGame game;

        public void Connect(NotebookGame controller)
        {
            game = controller;
            resume.onClick.AddListener(game.Resume);
            settings.onClick.AddListener(game.OpenSettings);
            title.onClick.AddListener(() => game.AskToLeave(NotebookGame.LeaveChoice.Title));
            quit.onClick.AddListener(() => game.AskToLeave(NotebookGame.LeaveChoice.Quit));
            confirm.onClick.AddListener(game.ConfirmLeave);
            cancel.onClick.AddListener(game.CancelLeave);
        }

        public void Render(NotebookGame.LeaveChoice choice)
        {
            bool confirming = choice != NotebookGame.LeaveChoice.None;
            actions.SetActive(!confirming);
            confirmation.SetActive(confirming);
            if (!confirming) return;
            if (choice == NotebookGame.LeaveChoice.NewRun)
            {
                question.text = GameLanguage.Text("새 게임을 시작할까요? 기존 저장 기록을 덮어씁니다.");
                return;
            }
            bool saved = game.IsSavingCampaign && game.SaveNotice.Length == 0;
            question.text = GameLanguage.Text(choice == NotebookGame.LeaveChoice.Title
                ? saved ? "진행을 저장하고 타이틀로 돌아갈까요?" : "타이틀로 돌아갈까요? 현재 진행은 저장되지 않습니다."
                : saved ? "진행을 저장하고 게임을 종료할까요?" : "게임을 종료할까요? 현재 진행은 저장되지 않습니다.");
        }
    }
}
