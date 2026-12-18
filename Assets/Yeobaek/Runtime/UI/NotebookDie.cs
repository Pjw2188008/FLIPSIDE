using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Yeobaek
{
    // 사용할 주사위 하나의 눈금과 선택·소모 표시를 그리고 드래그 입력을 받는다.
    public sealed class NotebookDie : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private Image selection, dropTarget;
        [SerializeField] private Image[] pips;
        [SerializeField] private TMP_Text spent;
        [SerializeField] private Animator animator;
        public int Index { get; private set; }
        public bool Available { get; private set; }
        private Action<int> selected;
        private static readonly int[][] Faces =
        {
            Array.Empty<int>(), new[] { 4 }, new[] { 0, 8 }, new[] { 0, 4, 8 }, new[] { 0, 2, 6, 8 },
            new[] { 0, 2, 4, 6, 8 }, new[] { 0, 2, 3, 5, 6, 8 }
        };

        private void Awake() => button.onClick.AddListener(() => selected?.Invoke(Index));

        public void Bind(int index, int value, bool enabled, bool active, bool target, Action<int> select)
        {
            Index = index;
            Available = enabled && value > 0;
            selected = select;
            button.interactable = Available;
            selection.enabled = active;
            dropTarget.enabled = target;
            spent.enabled = value == 0;
            for (int i = 0; i < pips.Length; i++) pips[i].enabled = Array.IndexOf(Faces[value], i) >= 0;
        }

        public void Roll(int speed)
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;
            animator.speed = speed;
            animator.Play("Pulse", 0, 0);
        }

        public void OnBeginDrag(PointerEventData eventData) { if (Available) dropTarget.enabled = true; }
        public void OnDrag(PointerEventData eventData) { }
        public void OnEndDrag(PointerEventData eventData) => dropTarget.enabled = false;
    }
}
