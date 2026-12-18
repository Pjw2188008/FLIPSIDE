using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yeobaek
{
    // 공격·이동 등 범위 표식에 표시할 개수를 제어한다.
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

    /// <summary>이동·공격·선택 상태에 대응하는 표식의 종류다.</summary>
    public enum Marker { Move, Charge, Now, After, Pierce, Cross, Target, Chosen, Mirror, Invalid, Path }
}
