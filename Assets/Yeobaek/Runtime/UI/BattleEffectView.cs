using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yeobaek
{
    // 전투 이펙트 한 개의 위치, 숫자와 투명도를 표시한다.
    public sealed class BattleEffectView : MonoBehaviour
    {
        [SerializeField] private Image art;
        [SerializeField] private TMP_Text amount;
        [SerializeField] private CanvasGroup opacity;
        [SerializeField] private Animator animator;
        [Tooltip("피해량 표시가 위쪽으로 움직이는 셀 크기 대비 거리.")]
        [Range(0, 2)] [SerializeField] private float floatDistance = .42f;
        private Vector3 origin;
        private float strength;

        public void Present(Vector3 position, string label, int speed, float textScale = 1, float alpha = 1)
        {
            origin = position;
            strength = alpha;
            transform.position = position;
            if (amount != null)
            {
                amount.text = label ?? "";
                amount.transform.localScale *= textScale;
            }
            if (animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null)
            {
                animator.speed = speed;
                animator.Play("Pulse", 0, 0);
            }
        }

        public void Animate(float t, Vector3? pathPosition, float cellHeight, bool traveling = false)
        {
            opacity.alpha = t < 0 || t >= 1 ? 0 : strength * (traveling ? 1 : 1 - t);
            t = Mathf.Clamp01(t);
            transform.position = pathPosition ?? origin + Vector3.up * (cellHeight * floatDistance * t);
        }
    }
}
