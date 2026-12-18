using UnityEngine;

namespace Yeobaek
{
    // 지도 효과의 발동 규칙과 예고·발동 시 사용할 그림 및 색상을 연결한다.
    [CreateAssetMenu(menuName = "여백 전술/맵 효과")]
    public sealed class MapEffectAsset : ScriptableObject
    {
        [SerializeField] private MapEffectRules rules = new MapEffectRules();
        [SerializeField] private Sprite icon;
        [SerializeField] private string mark;
        [SerializeField] private Color ink = Color.black, forecast = new Color(.56f, .3f, .69f, 1);
        [SerializeField] private BattleEffectView activation;
        public MapEffectRules Rules => rules;
        public Sprite Icon => icon;
        public string Mark => mark;
        public Color Ink => ink;
        public Color Forecast => forecast;
        public BattleEffectView Activation => activation;
    }
}
