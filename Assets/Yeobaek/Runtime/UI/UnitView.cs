using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yeobaek
{
    public sealed class UnitView : MonoBehaviour
    {
        [SerializeField] private Image artwork, weakness, active;
        [SerializeField] private Slider health;
        [SerializeField] private TMP_Text shield;
        [SerializeField] private Animator animator;

        public void Present(Unit unit, bool miniature, bool weak, bool acting)
        {
            health.gameObject.SetActive(!miniature);
            health.SetValueWithoutNotify(unit.Max > 0 ? (float)unit.Hp / unit.Max : 0);
            shield.gameObject.SetActive(!miniature && unit.Shield > 0);
            shield.text = unit.Shield > 0 ? $"◇ {unit.Shield}" : "";
            weakness.enabled = weak;
            active.enabled = acting;
        }

        public void Pulse(int speed)
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;
            animator.speed = speed;
            animator.Play("Pulse", 0, 0);
        }
    }
}
