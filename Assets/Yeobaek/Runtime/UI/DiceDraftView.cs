using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yeobaek
{
    // 턴 시작의 주사위 후보 목록과 선택 개수, 확정 버튼을 관리한다.
    public sealed class DiceDraftView : MonoBehaviour
    {
        [SerializeField] private TMP_Text heading, count;
        [SerializeField] private Button confirm;
        [SerializeField] private RectTransform candidates;
        [SerializeField] private DiceDraftToken tokenPrefab;
        private NotebookGame game;
        private readonly List<DiceDraftToken> tokens = new List<DiceDraftToken>();
        public Component PracticeTarget => game.CanConfirmDice ? (Component)confirm : tokens[game.DraftSelectedCount];

        public void Connect(NotebookGame controller)
        {
            game = controller;
            tokens.AddRange(candidates.GetComponentsInChildren<DiceDraftToken>(true));
            confirm.onClick.AddListener(game.ConfirmDraftDice);
        }

        public void Render()
        {
            var battle = game.Battle;
            gameObject.SetActive(battle.DraftPending);
            if (!battle.DraftPending) return;
            heading.text = game.InPractice
                ? game.DraftSelectedCount == battle.DiceToKeep ? GameLanguage.Text("선택 확정")
                    : GameLanguage.Format("다음 눈금 · {0}", battle.RolledDice[game.DraftSelectedCount])
                : game.DraftSelectedCount == battle.DiceToKeep ? GameLanguage.Text("선택 확정 [F]")
                : game.ExcludedCount > 0 ? GameLanguage.Format("우클릭 제외 {0} / {1}", game.ExcludedCount, battle.RolledDice.Count - battle.DiceToKeep)
                : battle.RolledDice.Count > battle.DiceToKeep
                    ? GameLanguage.Text(battle.Party.Count > 1 ? "공용 주사위 · 우클릭 제외" : "주사위 · 우클릭 제외")
                : GameLanguage.Text("주사위 선택");
            count.text = GameLanguage.Format("선택 {0} / {1}", game.DraftSelectedCount, battle.DiceToKeep);
            confirm.interactable = game.CanConfirmDice;
            for (int i = 0; i < battle.RolledDice.Count; i++)
            {
                if (tokens.Count <= i) tokens.Add(Instantiate(tokenPrefab, candidates, false));
                var token = tokens[i];
                token.gameObject.SetActive(true);
                token.Bind(game, i, battle.RolledDice[i], game.IsDraftSelected(i));
            }
            for (int i = battle.RolledDice.Count; i < tokens.Count; i++) tokens[i].gameObject.SetActive(false);
        }

        public void DiscardUnselected()
        {
            confirm.interactable = false;
            for (int i = 0; i < game.Battle.RolledDice.Count; i++)
                tokens[i].Settle(game.IsDraftSelected(i));
        }
    }
}
