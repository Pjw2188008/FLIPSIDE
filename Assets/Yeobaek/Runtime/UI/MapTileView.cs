using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yeobaek
{
    public enum SideMark { Link, Linked, Summon }

    public sealed class MapTileView : MonoBehaviour
    {
        [SerializeField] private Image wash, outline, forecastOutline, icon;
        [SerializeField] private TMP_Text symbol;
        [SerializeField] private Color linkInk = new Color(.13f, .39f, .44f);
        [SerializeField] private Color summonInk = new Color(.56f, .23f, .56f);

        public void Present(SideMark mark)
        {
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

        public void Present(MapEffectAsset asset, MapMark mark)
        {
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
            icon.enabled = icon.sprite != null && (active || asset.Rules.kind is MapEffectKind.Storm or MapEffectKind.Tear || mark == MapMark.Removed);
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
