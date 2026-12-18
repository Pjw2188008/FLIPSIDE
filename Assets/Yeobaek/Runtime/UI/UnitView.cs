using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yeobaek
{
    // 유닛 그림, 체력과 상태 표시를 실제 전투 상태에 맞춘다.
    public sealed class UnitView : MonoBehaviour
    {
        [SerializeField] private Image artwork, weakness, active;
        [SerializeField] private Slider health;
        [SerializeField] private TMP_Text shield;
        [SerializeField] private Animator animator;
        private Color ink;
        private Image.Type artworkType;
        private Quaternion baseAngle;
        private bool initialized;

        private MapTileView badge;
        public void ShowOrder(MapTileView prefab, string id)
        {
            if (id != null && badge == null) badge = Instantiate(prefab, transform, false);
            if (badge == null) return;
            badge.gameObject.SetActive(id != null);
            if (id != null) badge.Order(id);
        }

        private void SaveInk()
        {
            if (initialized) return;
            initialized = true;
            ink = artwork.color;
            artworkType = artwork.type;
            baseAngle = artwork.rectTransform.localRotation;
        }

        public void Present(Unit unit, bool miniature, bool weak, bool acting)
        {
            SaveInk();
            DrawInk(1, 0, 0);
            health.gameObject.SetActive(!miniature);
            health.SetValueWithoutNotify(unit.Max > 0 ? (float)unit.Hp / unit.Max : 0);
            shield.gameObject.SetActive(!miniature && unit.Shield > 0);
            shield.text = unit.Shield > 0 ? $"◇ {unit.Shield}" : "";
            weakness.enabled = weak;
            active.enabled = acting;
        }

        public void DrawInk(float remaining, float flash, float tilt)
        {
            SaveInk();
            artwork.type = remaining < 1 ? Image.Type.Filled : artworkType;
            if (remaining < 1)
            {
                artwork.fillMethod = Image.FillMethod.Horizontal;
                artwork.fillOrigin = 0;
                artwork.fillAmount = Mathf.Clamp01(remaining);
            }
            var tint = Color.Lerp(ink, new Color(1, .88f, .73f, ink.a), Mathf.Clamp01(flash));
            tint.a *= Mathf.Lerp(.26f, 1, remaining);
            artwork.color = tint;
            artwork.rectTransform.localRotation = baseAngle * Quaternion.Euler(0, 0, tilt);
        }

        public void HideDeadLabels()
        {
            health.gameObject.SetActive(false);
            shield.gameObject.SetActive(false);
            weakness.enabled = active.enabled = false;
        }

        public void Pulse(int speed)
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;
            animator.speed = speed;
            animator.Play("Pulse", 0, 0);
        }
    }
}
