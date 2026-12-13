using TMPro;
using UnityEngine;
using UnityEngine.UI;
using L = Yeobaek.GameLanguage;

namespace Yeobaek
{
    public sealed class MapEffectHeader : MonoBehaviour
    {
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text title, summary, timing, details;
        [SerializeField] private Button info;
        private MapEffectRules current;

        private void Awake() => info.onClick.AddListener(() => details.transform.parent.gameObject
            .SetActive(!details.transform.parent.gameObject.activeSelf));

        public void Present(Battle battle, MapEffectAsset asset)
        {
            var rules = battle.MapEffect;
            if (current != rules)
            {
                current = rules;
                details.transform.parent.gameObject.SetActive(false);
            }
            gameObject.SetActive(rules != null);
            if (rules == null) return;
            icon.sprite = asset != null ? asset.Icon : null;
            icon.color = asset != null ? asset.Ink : Color.black;
            icon.enabled = icon.sprite != null;
            title.text = L.Text(rules.title);
            summary.text = L.Format(rules.summary ?? "", rules.damage, rules.shield, rules.interval);
            details.text = L.Format(rules.details ?? "", rules.damage, rules.shield, rules.interval);
            if (rules.kind == MapEffectKind.Fold && rules.foldPassage && rules.allies)
                details.text += "\n" + L.Text("양면의 접힘 칸을 통과할 수 있습니다.");
            if (rules.kind == MapEffectKind.Tear && rules.tearAttackReach > 0)
                details.text += "\n" + L.Format("찢어진 칸에서 {0}칸 이내라면 반대 면을 공격할 수 있습니다.", rules.tearAttackReach);
            int next = battle.MapNextRound;
            int shift = battle.MapNextShift;
            timing.text = shift > 0 ? shift == battle.Turn ? L.Text("이번 라운드 종료 · 구역 변경") :
                L.Format("매 라운드 종료 · 구역 변경까지 {0}턴", shift - battle.Turn) :
                next == 0 ? L.Text(rules.kind == MapEffectKind.Tear ? "예정된 제거 없음" : "상시 적용") :
                next == battle.Turn ? L.Text("이번 라운드 종료") :
                L.Format("발동까지 {0}턴", next - battle.Turn);
        }
    }
}
