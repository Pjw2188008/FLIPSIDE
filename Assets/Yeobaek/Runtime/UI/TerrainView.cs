using TMPro;
using UnityEngine;

namespace Yeobaek
{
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
