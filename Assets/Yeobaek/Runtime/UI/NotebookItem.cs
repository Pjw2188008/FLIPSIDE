using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Yeobaek
{
    // 카드와 목록 항목에 공통으로 쓰는 입력과 외형을 묶는다.
    public sealed class NotebookItem : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDropHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private TMP_Text title, category, detail;
        [SerializeField] private Image artwork, selection, categoryMarker;
        [SerializeField] private CanvasGroup contents;
        [SerializeField] private Animator animator;
        [SerializeField] private EffectTiles effects;
        public Action Clicked, Entered, Exited, Focused;
        public Action<int> DieDropped;

        private void Awake()
        {
            if (button != null) button.onClick.AddListener(() => Clicked?.Invoke());
        }

        public void Bind(string name, string kind = "", string description = "", Sprite art = null, Color? accent = null,
            string[] stats = null)
        {
            title.text = name;
            if (category != null) category.text = kind;
            if (detail != null) detail.text = description;
            if (effects != null) effects.Bind(stats);
            if (artwork != null)
            {
                artwork.sprite = art;
                artwork.enabled = art != null;
            }
            if (accent.HasValue && categoryMarker != null) categoryMarker.color = accent.Value;
        }

        public void ShowState(bool selected, bool dim = false, bool enabled = true, bool available = false)
        {
            if (selection != null) selection.enabled = selected || available;
            if (contents != null) contents.alpha = dim ? .84f : 1;
            if (button != null) button.interactable = enabled;
        }

        public void Pulse(int speed)
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;
            animator.speed = speed;
            animator.Play("Pulse", 0, 0);
        }

        public void OnPointerEnter(PointerEventData eventData) => Entered?.Invoke();
        public void OnPointerExit(PointerEventData eventData) => Exited?.Invoke();
        public void OnSelect(BaseEventData eventData) => Focused?.Invoke();
        public void OnDrop(PointerEventData eventData)
        {
            if (eventData.pointerDrag != null && eventData.pointerDrag.TryGetComponent(out NotebookDie die) && die.Available)
                DieDropped?.Invoke(die.Index);
        }
    }
}
