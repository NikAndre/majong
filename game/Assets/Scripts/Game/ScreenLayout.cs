using UnityEngine;

namespace TileMatch.Game
{
    /// <summary>
    /// Раскладка экрана в мировых координатах ортокамеры: полоса HUD сверху, поле, лоток снизу — всё внутри
    /// безопасной зоны. Поле масштабируется равномерно (без растягивания) под любое соотношение сторон:
    /// на 16:9–21:9 ограничивает ширина, на 4:3 — высота.
    /// </summary>
    public struct ScreenLayout
    {
        public float TileSize;
        /// <summary>Левый верхний угол сетки полуплиток слоя 0.</summary>
        public Vector2 Origin;
        public Vector2 LayerOffset;
        public float SlotSize;
        public float SlotStep;
        public Vector2 TrayCenter;
        public Rect TrayPanel;

        public static ScreenLayout Compute(Camera camera, Rect safeAreaPx, ViewSettings s,
            int widthHalves, int heightHalves, int layerCount, int trayCapacity)
        {
            Vector3 min = camera.ScreenToWorldPoint(new Vector3(safeAreaPx.xMin, safeAreaPx.yMin, 0f));
            Vector3 max = camera.ScreenToWorldPoint(new Vector3(safeAreaPx.xMax, safeAreaPx.yMax, 0f));
            float safeW = max.x - min.x;
            float safeH = max.y - min.y;
            float margin = safeW * s.SideMargin;

            var layout = new ScreenLayout();

            // Лоток: место под 7 (8 с «+1 слот») мест по ширине, не выше доли полосы лотка.
            float trayBandH = safeH * s.TrayBand;
            float slotsWidth = safeW - 2f * margin;
            layout.SlotStep = Mathf.Min(slotsWidth / (trayCapacity + 0.4f), trayBandH * 0.62f);
            layout.SlotSize = layout.SlotStep * 0.92f;
            layout.TrayCenter = new Vector2((min.x + max.x) * 0.5f, min.y + trayBandH * 0.5f);
            float panelW = layout.SlotStep * (trayCapacity + 0.4f);
            float panelH = layout.SlotStep * 1.3f;
            layout.TrayPanel = new Rect(layout.TrayCenter.x - panelW * 0.5f, layout.TrayCenter.y - panelH * 0.5f, panelW, panelH);

            // Поле.
            float areaTop = max.y - safeH * s.HudBand;
            float areaBottom = min.y + trayBandH + layout.SlotStep * 0.3f;
            float areaLeft = min.x + margin;
            float areaRight = max.x - margin;
            float areaW = areaRight - areaLeft;
            float areaH = areaTop - areaBottom;

            int extraLayers = Mathf.Max(0, layerCount - 1);
            Vector2 lo = s.LayerOffset;
            float widthTiles = widthHalves * 0.5f + Mathf.Abs(lo.x) * extraLayers + Mathf.Abs(s.ShadowOffset.x);
            float heightTiles = heightHalves * 0.5f + Mathf.Abs(lo.y) * extraLayers + Mathf.Abs(s.ShadowOffset.y);
            float ts = Mathf.Min(areaW / widthTiles, areaH / heightTiles, safeW * s.MaxTileWidthShare);
            layout.TileSize = ts;
            layout.LayerOffset = lo * ts;

            // Рамка поля с учётом сдвига слоёв, центрируем в области.
            float boxMinX = Mathf.Min(0f, lo.x * extraLayers) * ts;
            float boxMaxX = widthHalves * 0.5f * ts + Mathf.Max(0f, lo.x * extraLayers) * ts;
            float boxMaxY = Mathf.Max(0f, lo.y * extraLayers) * ts;
            float boxMinY = -heightHalves * 0.5f * ts + Mathf.Min(0f, lo.y * extraLayers) * ts;
            var areaCenter = new Vector2((areaLeft + areaRight) * 0.5f, (areaTop + areaBottom) * 0.5f);
            var boxCenter = new Vector2((boxMinX + boxMaxX) * 0.5f, (boxMinY + boxMaxY) * 0.5f);
            layout.Origin = areaCenter - boxCenter;
            return layout;
        }

        /// <summary>Центр плитки по координатам схемы (полуплитки, y вниз) и слою.</summary>
        public Vector3 TileCenter(int x, int y, int z)
        {
            return new Vector3(
                Origin.x + (x * 0.5f + 0.5f) * TileSize + z * LayerOffset.x,
                Origin.y - (y * 0.5f + 0.5f) * TileSize + z * LayerOffset.y,
                0f);
        }

        public Vector3 SlotCenter(int slot, int capacity)
        {
            return new Vector3(TrayCenter.x + (slot - (capacity - 1) * 0.5f) * SlotStep, TrayCenter.y, 0f);
        }
    }
}
