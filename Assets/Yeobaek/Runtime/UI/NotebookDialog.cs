using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yeobaek
{
    public sealed class NotebookDialog : MonoBehaviour
    {
        [SerializeField] private TMP_Text title, subtitle, detail;
        [SerializeField] private TMP_Text[] stats;
        [SerializeField] private RectTransform items;
        [SerializeField] private NotebookItem itemPrefab;
        [SerializeField] private Button primary, secondary;
        public TMP_Text Title => title;
        public TMP_Text Subtitle => subtitle;
        public TMP_Text Detail => detail;
        public TMP_Text[] Stats => stats;
        public RectTransform Items => items;
        public NotebookItem ItemPrefab => itemPrefab;
        public Button Primary => primary;
        public Button Secondary => secondary;
    }
}
