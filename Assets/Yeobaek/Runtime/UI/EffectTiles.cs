using TMPro;
using UnityEngine;

namespace Yeobaek
{
    public sealed class EffectTiles : MonoBehaviour
    {
        [SerializeField] private TMP_Text[] values;

        public void Bind(string[] effects)
        {
            int count = effects?.Length ?? 0;
            gameObject.SetActive(count > 0);
            for (int i = 0; i < values.Length; i++)
            {
                bool visible = i < count;
                values[i].transform.parent.gameObject.SetActive(visible);
                if (visible) values[i].text = effects[i];
            }
        }
    }
}
