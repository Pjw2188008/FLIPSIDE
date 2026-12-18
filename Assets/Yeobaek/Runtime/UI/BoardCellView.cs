using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Yeobaek
{
    // 한 칸의 지형과 상태 표시를 갱신하고 포인터 입력을 전달한다.
    public sealed class BoardCellView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private RectTransform terrainLayer, ranges;
        [SerializeField] private TMP_Text prediction;
        private string terrainId;
        private TerrainView terrainView;
        private readonly Dictionary<Marker, RangeView> markers = new Dictionary<Marker, RangeView>();
        private readonly Dictionary<(MapMark, bool), MapTileView> mapMarks = new Dictionary<(MapMark, bool), MapTileView>();
        private readonly Dictionary<SideMark, MapTileView> sideMarks = new Dictionary<SideMark, MapTileView>();
        private Action click, enter, exit;
        public RectTransform Rect => (RectTransform)transform;

        private void Awake() => button.onClick.AddListener(() => click?.Invoke());
        public void Bind(Action clicked, Action entered, Action exited)
        {
            click = clicked;
            enter = entered;
            exit = exited;
        }

        public void SetTerrain(TerrainAsset terrain, bool miniature)
        {
            string id = terrain != null ? terrain.Rules.id : null;
            if (terrainId != id)
            {
                if (terrainView != null) { terrainView.gameObject.SetActive(false); Destroy(terrainView.gameObject); }
                terrainView = terrain != null && terrain.Prefab != null ? Instantiate(terrain.Prefab, terrainLayer, false) : null;
                terrainId = id;
            }
            if (terrainView != null) terrainView.Present(terrain.Rules.mark, miniature);
        }

        public void RefreshMarkers()
        {
            foreach (var marker in markers.Values) marker.gameObject.SetActive(false);
            foreach (var mark in mapMarks.Values) mark.gameObject.SetActive(false);
            foreach (var mark in sideMarks.Values) mark.gameObject.SetActive(false);
        }

        public void MarkSide(MapTileView prefab, SideMark mark)
        {
            if (!sideMarks.TryGetValue(mark, out var view))
            {
                view = Instantiate(prefab, ranges, false);
                sideMarks.Add(mark, view);
            }
            view.gameObject.SetActive(true);
            view.transform.SetAsLastSibling();
            view.Present(mark);
        }

        public void MarkMap(MapTileView prefab, MapEffectAsset asset, MapMark mark, bool secondary)
        {
            if (!mapMarks.TryGetValue((mark, secondary), out var view))
            {
                view = Instantiate(prefab, ranges, false);
                mapMarks.Add((mark, secondary), view);
            }
            view.gameObject.SetActive(true);
            view.transform.SetAsLastSibling();
            view.Present(asset, mark, secondary);
        }
        public void Mark(Marker key, RangeView prefab, bool miniature, int count)
        {
            if (prefab == null) return;
            if (!markers.TryGetValue(key, out var view))
            {
                view = Instantiate(prefab, ranges, false);
                markers.Add(key, view);
            }
            view.gameObject.SetActive(true);
            view.Present(count, miniature);
        }

        public void Preview(string value) => prediction.text = value;

        public void OnPointerEnter(PointerEventData eventData) => enter?.Invoke();
        public void OnPointerExit(PointerEventData eventData) => exit?.Invoke();
    }
}
