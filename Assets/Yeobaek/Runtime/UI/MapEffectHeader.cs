using TMPro;
using UnityEngine;
using UnityEngine.UI;
using L = Yeobaek.GameLanguage;

namespace Yeobaek
{
    // 전장 상단에 지도 효과의 순서와 다음 발동 정보를 표시한다.
    public sealed class MapEffectHeader : MonoBehaviour
    {
        [SerializeField] private Image icon, firstIcon, secondIcon;
        [SerializeField] private TMP_Text title, summary, timing, details;
        [SerializeField] private Button info;
        private MapEffectRules current;

        private void Awake() => info.onClick.AddListener(() => details.transform.parent.gameObject
            .SetActive(!details.transform.parent.gameObject.activeSelf));

        private static string Compact(Battle battle, Battle.MapLayer layer, MapEffectAsset asset)
        {
            var rules = layer.Rules;
            string effect = rules.kind switch
            {
                MapEffectKind.Ink => L.Format("턴 끝 피해 {0}", rules.damage),
                MapEffectKind.Blessing => L.Format("턴 끝 보호막 +{0}", rules.shield),
                MapEffectKind.Fold => (L.English ? "Hit across folds" : "접힌 칸끼리 양면 공격"),
                MapEffectKind.Pressure => L.Format("반대 칸 피해 {0}", rules.damage),
                MapEffectKind.Tear => (L.English ? "Empty tiles vanish" : "빈칸만 사라짐"),
                _ => L.Format("줄 피해 {0}", rules.damage)
            };
            int shift = battle.NextShift(layer);
            int next = shift > 0 ? shift : battle.NextRound(layer);
            string when = next == 0 ? L.Text(rules.kind == MapEffectKind.Tear ? "제거 완료" : "상시 적용") :
                next == battle.Turn ? L.Text(shift > 0 ? "이번 턴 변경" : "이번 턴 발동") :
                L.Format(shift > 0 ? "{0}턴 후 변경" : "{0}턴 후 발동", next - battle.Turn);
            string color = ColorUtility.ToHtmlStringRGB(asset.Ink);
            string timer = next == 0 && rules.kind != MapEffectKind.Tear ? "" : $"  ·  {when}";
            return $"<color=#{color}><b>{L.Text(rules.title)}</b></color>   {effect}{timer}";
        }

        private static string Detail(MapEffectRules rules)
        {
            string text = L.Format(rules.details ?? "", rules.damage, rules.shield, rules.interval);
            if (rules.kind == MapEffectKind.Fold && rules.foldPassage && rules.allies)
                text += "\n" + L.Text("양면의 접힘 칸을 통과할 수 있습니다.");
            if (rules.kind == MapEffectKind.Tear && rules.tearAttackReach > 0)
                text += "\n" + L.Format("찢어진 칸에서 {0}칸 이내라면 반대 면을 공격할 수 있습니다.", rules.tearAttackReach);
            return text;
        }

        public void Present(Battle battle, MapEffectAsset asset, MapEffectAsset other = null)
        {
            var rules = battle.MapEffect;
            if (current != rules)
            {
                current = rules;
                details.transform.parent.gameObject.SetActive(false);
            }
            gameObject.SetActive(rules != null);
            if (rules == null) return;
            bool pair = battle.Layers.Count == 2 && other != null;
            firstIcon.gameObject.SetActive(pair);
            secondIcon.gameObject.SetActive(pair);
            icon.enabled = !pair && asset != null && asset.Icon != null;
            var first = pair ? firstIcon : icon;
            first.sprite = asset != null ? asset.Icon : null;
            first.color = asset != null ? asset.Ink : Color.black;
            title.text = L.Text(rules.title);
            summary.text = L.Format(rules.summary ?? "", rules.damage, rules.shield, rules.interval);
            details.text = Detail(rules);
            if (pair)
            {
                secondIcon.sprite = other.Icon;
                secondIcon.color = other.Ink;
                title.text = L.English ? "Map effects" : "맵 효과";
                summary.text = Compact(battle, battle.Layers[0], asset);
                timing.text = Compact(battle, battle.Layers[1], other);
                var second = battle.Layers[1].Rules;
                details.text = L.Text("맵 효과 · 위에서부터 적용") + "\n" + L.Text(rules.title) + " · " + details.text + "\n" +
                    L.Text(second.title) + " · " + Detail(second);
            }
            float h = Mathf.Max(58, details.GetPreferredValues(details.text, details.rectTransform.rect.width, Mathf.Infinity).y);
            details.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, h);
            ((RectTransform)details.transform.parent).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, h + 12);
            if (pair) return;
            int next = battle.MapNextRound;
            int shift = battle.MapNextShift;
            timing.text = shift > 0 ? shift == battle.Turn ? L.Text("이번 라운드 종료 · 구역 변경") :
                (L.English ? $"Tiles shift in {shift - battle.Turn} turns" : $"{shift - battle.Turn}턴 뒤 위치 변경") :
                next == 0 ? L.Text(rules.kind == MapEffectKind.Tear ? "예정된 제거 없음" : "상시 적용") :
                next == battle.Turn ? L.Text("이번 라운드 종료") :
                L.Format("발동까지 {0}턴", next - battle.Turn);
        }
    }
}
