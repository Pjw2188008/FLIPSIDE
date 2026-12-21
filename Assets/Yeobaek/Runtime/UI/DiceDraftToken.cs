using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Yeobaek
{
    // 턴 시작에 제시되는 후보 주사위 한 개의 선택과 강조를 처리한다.
    public sealed class DiceDraftToken : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler, ISelectHandler, IDeselectHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private NotebookDie face;
        [SerializeField] private CanvasGroup group;
        private NotebookGame game;
        private int index;

        private void Awake() => button.onClick.AddListener(() => game.ToggleDraftDie(index));
        private void OnDisable() => group.alpha = 1;

        public void Bind(NotebookGame controller, int position, int value, bool selected)
        {
            game = controller;
            index = position;
            bool needed = game.IsPracticeDraftDie(position);
            face.Bind(position, value, enabled: false, active: selected, target: needed && !selected, select: null);
            button.interactable = game.CanToggleDraftDie(position);
            if (!game.InputLocked) group.alpha = game.IsExcluded(index) ? .35f :
                game.InPractice && !needed && !selected ? .55f : 1;
        }

        public void Settle(bool kept)
        {
            button.interactable = false;
            if (!kept) StartCoroutine(Fade());
        }

        private IEnumerator Fade()
        {
            const float duration = .16f;
            float startAlpha = group.alpha;
            for (float remaining = duration; remaining > 0; remaining -= Time.unscaledDeltaTime * game.Speed)
            {
                group.alpha = startAlpha * remaining / duration;
                yield return null;
            }
            group.alpha = 0;
        }

        public void OnPointerClick(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Right && button.IsInteractable())
                game.ToggleDraftExclusion(index);
        }

        public void OnPointerEnter(PointerEventData _) => game?.HoverDraftDie(index);
        public void OnPointerExit(PointerEventData _) => game?.HoverDraftDie(-1);
        public void OnSelect(BaseEventData _) => game?.HoverDraftDie(index);
        public void OnDeselect(BaseEventData _) => game?.HoverDraftDie(-1);
    }
}
