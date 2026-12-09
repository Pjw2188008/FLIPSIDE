using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yeobaek
{
    public sealed class MapTileView : MonoBehaviour
    {
        [SerializeField] private Image wash, outline, forecastOutline, icon;
        [SerializeField] private TMP_Text symbol;

        public void Present(MapEffectAsset asset, MapMark mark)
        {
            bool active = mark == MapMark.Active;
            var ink = active || mark == MapMark.Removed ? asset.Ink : asset.Forecast;
            wash.enabled = active || mark == MapMark.Removed;
            wash.color = new Color(ink.r, ink.g, ink.b, mark == MapMark.Removed ? .5f : .19f);
            outline.enabled = active;
            forecastOutline.enabled = !active;
            outline.color = forecastOutline.color = ink;
            icon.sprite = asset.Icon;
            icon.color = ink;
            icon.enabled = icon.sprite != null && (active || asset.Rules.kind == MapEffectKind.Storm || mark == MapMark.Removed);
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
