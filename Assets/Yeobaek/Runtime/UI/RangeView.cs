using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yeobaek
{
    public sealed class RangeView : MonoBehaviour
    {
        [SerializeField] private TMP_Text counter;
        [SerializeField] private Image icon;
        public void Present(int count, bool miniature)
        {
            if (counter == null) return;
            counter.text = count > 0 ? count.ToString() : "";
            counter.enabled = count > 0 && !miniature;
        }
    }

    public enum Marker { Move, Charge, Now, After, Pierce, Cross, Target, Chosen, Mirror, Invalid, Path }
}
