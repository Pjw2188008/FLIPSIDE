using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yeobaek
{
    public sealed class BattleEffectView : MonoBehaviour
    {
        [SerializeField] private Image art;
        [SerializeField] private TMP_Text amount;
        [SerializeField] private CanvasGroup opacity;
        [SerializeField] private Animator animator;
        [Tooltip("피해량 표시가 위쪽으로 움직이는 셀 크기 대비 거리.")]
        [Range(0, 2)] [SerializeField] private float floatDistance = .42f;
        private Vector3 origin;

        public void Present(Vector3 position, string label, int speed)
        {
            origin = position;
            transform.position = position;
            if (amount != null) amount.text = label ?? "";
            if (animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null)
            {
                animator.speed = speed;
                animator.Play("Pulse", 0, 0);
            }
        }

        public void Animate(float t, Vector3? pathPosition, float cellHeight)
        {
            opacity.alpha = 1 - t;
            transform.position = pathPosition ?? origin + Vector3.up * (cellHeight * floatDistance * t);
        }
    }
}
