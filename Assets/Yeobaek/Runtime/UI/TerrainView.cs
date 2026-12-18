using TMPro;
using UnityEngine;

namespace Yeobaek
{
    // 전장 한 칸에 지형의 외형을 표시한다.
    public sealed class TerrainView : MonoBehaviour
    {
        [SerializeField] private TMP_Text symbol;
        public void Present(string mark, bool miniature)
        {
            symbol.text = mark;
            symbol.enabled = !miniature;
        }
    }
}
