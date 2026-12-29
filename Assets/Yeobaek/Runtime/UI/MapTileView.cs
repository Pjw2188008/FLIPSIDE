using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yeobaek
{
    // 칸에 겹친 지도 효과와 양면 전투 표식을 구별해 그린다.

    /// <summary>양면 전투에서 특정 칸에 덧붙일 표식 종류다.</summary>
    public enum SideMark { Link, Linked, Summon, Stronghold, Transfer, CommandRange, FrontBookmark, BackBookmark }

    public sealed class MapTileView : MonoBehaviour
    {
        [SerializeField] private Image wash, outline, forecastOutline, icon;
        [SerializeField] private TMP_Text symbol;
        [SerializeField] private Color linkInk = new Color(.13f, .39f, .44f);
        [SerializeField] private Color summonInk = new Color(.56f, .23f, .56f);

        [SerializeField] private Sprite attackIcon, flipIcon, centreIcon, drainIcon;
        [SerializeField] private Color commandInk;
        [SerializeField, Range(.25f, .7f)] private float orderSize;
        private bool inset;

        public void Order(string id)
        {
            var rect = (RectTransform)transform;
            rect.anchorMin = new Vector2(.5f - orderSize / 2, .68f);
            rect.anchorMax = new Vector2(.5f + orderSize / 2, .68f + orderSize);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            icon.enabled = wash.enabled = outline.enabled = true;
            forecastOutline.enabled = symbol.enabled = false;
            wash.color = new Color(1, .98f, .83f);
            icon.color = outline.color = commandInk;
            icon.rectTransform.anchorMin = Vector2.one * .1f;
            icon.rectTransform.anchorMax = Vector2.one * .9f;
            icon.sprite = id switch { "order" => attackIcon, "foldOrder" => flipIcon, "living" => centreIcon, _ => drainIcon };
        }

        public void Present(SideMark mark)
        {
            if (mark is SideMark.FrontBookmark or SideMark.BackBookmark)
            {
                bool front = mark == SideMark.FrontBookmark;
                var color = front ? new Color(.65f, .21f, .12f) : new Color(.23f, .25f, .68f);
                wash.enabled = outline.enabled = symbol.enabled = true;
                forecastOutline.enabled = icon.enabled = false;
                wash.color = new Color(color.r, color.g, color.b, .14f);
                outline.color = symbol.color = color;
                symbol.rectTransform.anchorMin = new Vector2(.02f, .42f);
                symbol.rectTransform.anchorMax = new Vector2(.5f, .98f);
                symbol.text = front ? "A" : "B";
                return;
            }
            if (mark is SideMark.Stronghold or SideMark.Transfer or SideMark.CommandRange)
            {
                bool range = mark == SideMark.CommandRange;
                wash.enabled = range;
                wash.color = new Color(commandInk.r, commandInk.g, commandInk.b, .18f);
                forecastOutline.enabled = !range;
                outline.enabled = range;
                outline.color = forecastOutline.color = icon.color = commandInk;
                symbol.enabled = false;
                icon.enabled = !range;
                icon.sprite = mark == SideMark.Transfer ? flipIcon : centreIcon;
                icon.rectTransform.anchorMin = Vector2.one * .23f;
                icon.rectTransform.anchorMax = Vector2.one * .77f;
                return;
            }
            bool summon = mark == SideMark.Summon;
            var ink = summon ? summonInk : linkInk;
            wash.enabled = icon.enabled = false;
            outline.enabled = !summon;
            forecastOutline.enabled = summon;
            outline.color = forecastOutline.color = symbol.color = ink;
            symbol.enabled = true;
            symbol.rectTransform.anchorMin = new Vector2(.03f, .57f);
            symbol.rectTransform.anchorMax = new Vector2(.37f, .98f);
            symbol.text = summon ? "+" : mark == SideMark.Linked ? "✓" : "↔";
        }

        public void Present(MapEffectAsset asset, MapMark mark, bool secondary)
        {
            if (secondary && mark != MapMark.Removed && !inset)
            {
                inset = true;
                icon.rectTransform.anchorMin = new Vector2(.03f, .61f);
                icon.rectTransform.anchorMax = new Vector2(.34f, .97f);
                symbol.rectTransform.anchorMin = new Vector2(.03f, .02f);
                symbol.rectTransform.anchorMax = new Vector2(.36f, .43f);
                foreach (var edge in new[] { outline, forecastOutline })
                {
                    edge.rectTransform.offsetMin = Vector2.one * 4;
                    edge.rectTransform.offsetMax = Vector2.one * -4;
                }
            }
            bool active = mark == MapMark.Active;
            var ink = active || mark == MapMark.Removed ? asset.Ink : asset.Forecast;
            wash.enabled = active || mark == MapMark.Removed;
            wash.color = new Color(ink.r, ink.g, ink.b, mark == MapMark.Removed ? .5f : .19f);
            bool fold = asset.Rules.kind == MapEffectKind.Fold;
            outline.enabled = active && !fold;
            forecastOutline.enabled = !active || fold;
            outline.color = forecastOutline.color = ink;
            icon.sprite = asset.Icon;
            icon.color = ink;
            icon.enabled = icon.sprite != null && (secondary || active || asset.Rules.kind is MapEffectKind.Storm or MapEffectKind.Tear || mark == MapMark.Removed);
            if (mark == MapMark.Removed)
            {
                icon.rectTransform.anchorMin = new Vector2(.09f, .09f);
                icon.rectTransform.anchorMax = new Vector2(.91f, .91f);
            }
            symbol.enabled = !active || !icon.enabled;
            symbol.color = ink;
            symbol.text = mark switch
            {
                MapMark.Forecast => "!",
                MapMark.Pending => "…",
                MapMark.Removed => "×",
                _ => asset.Mark
            };
        }
    }
}
