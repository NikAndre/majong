using UnityEngine;

namespace TileMatch.Game
{
    /// <summary>
    /// Настройки отображения прототипа: длительности анимаций, затемнение, раскладка экрана, цвета заглушек.
    /// Время полёта в лоток задаётся здесь, а не в коде (бюджет CLAUDE.md: 0,2–0,3 с).
    /// </summary>
    [CreateAssetMenu(menuName = "Tile Match/View Settings", fileName = "ViewSettings")]
    public sealed class ViewSettings : ScriptableObject
    {
        [Header("Анимации, секунды")]
        [SerializeField, Range(0.2f, 0.3f)] private float _flightDuration = 0.25f;
        [SerializeField, Range(0.05f, 0.4f)] private float _shiftDuration = 0.12f;
        [SerializeField, Range(0.05f, 0.4f)] private float _openDuration = 0.18f;
        [SerializeField, Range(0.05f, 0.5f)] private float _burnDuration = 0.22f;
        [SerializeField, Range(0.05f, 0.4f)] private float _flipDuration = 0.2f;
        [SerializeField, Range(0.05f, 0.4f)] private float _shakeDuration = 0.18f;
        [SerializeField, Range(0f, 2f)] private float _endScreenDelay = 0.35f;

        [Header("Плитки")]
        [Tooltip("Яркость закрытой плитки: 0,6–0,7 = затемнение на 30–40 %.")]
        [SerializeField, Range(0.6f, 0.7f)] private float _closedBrightness = 0.65f;
        [Tooltip("Зазор между плитками, доля стороны плитки.")]
        [SerializeField, Range(0f, 0.2f)] private float _tileGap = 0.06f;
        [Tooltip("Сдвиг каждого следующего слоя, доли стороны плитки (x вправо, y вверх).")]
        [SerializeField] private Vector2 _layerOffset = new Vector2(-0.06f, 0.08f);
        [Tooltip("Смещение тени, доли стороны плитки.")]
        [SerializeField] private Vector2 _shadowOffset = new Vector2(0.035f, -0.05f);
        [Tooltip("Масштаб плитки в момент тапа — мгновенный отклик в кадре тапа.")]
        [SerializeField, Range(1f, 1.3f)] private float _tapLiftScale = 1.1f;

        [Header("Экран, доли безопасной зоны")]
        [SerializeField, Range(0.04f, 0.2f)] private float _hudBand = 0.08f;
        [SerializeField, Range(0.08f, 0.25f)] private float _trayBand = 0.12f;
        [Tooltip("Панель бустеров под лотком, доля высоты безопасной зоны.")]
        [SerializeField, Range(0.05f, 0.2f)] private float _boosterBand = 0.1f;
        [SerializeField, Range(0f, 0.1f)] private float _sideMargin = 0.03f;
        [Tooltip("Плитка не крупнее этой доли ширины безопасной зоны (маленькие уровни).")]
        [SerializeField, Range(0.1f, 0.3f)] private float _maxTileWidthShare = 0.24f;

        [Header("Цвета")]
        [SerializeField] private Color _background = new Color(0.16f, 0.27f, 0.33f);
        [SerializeField] private Color _tileFace = new Color(1f, 0.97f, 0.88f);
        [SerializeField] private Color _tileBack = new Color(0.36f, 0.45f, 0.62f);
        [SerializeField] private Color _shadow = new Color(0f, 0f, 0f, 0.35f);
        [SerializeField] private Color _trayPanel = new Color(0.10f, 0.17f, 0.21f);
        [SerializeField] private Color _traySlot = new Color(0.22f, 0.33f, 0.39f);
        [SerializeField] private Color _ice = new Color(0.72f, 0.9f, 1f, 0.55f);
        [SerializeField] private Color _lock = new Color(0.25f, 0.2f, 0.15f, 0.95f);

        public float FlightDuration => _flightDuration;
        public float ShiftDuration => _shiftDuration;
        public float OpenDuration => _openDuration;
        public float BurnDuration => _burnDuration;
        public float FlipDuration => _flipDuration;
        public float ShakeDuration => _shakeDuration;
        public float EndScreenDelay => _endScreenDelay;
        public float ClosedBrightness => _closedBrightness;
        public float TileGap => _tileGap;
        public Vector2 LayerOffset => _layerOffset;
        public Vector2 ShadowOffset => _shadowOffset;
        public float TapLiftScale => _tapLiftScale;
        public float HudBand => _hudBand;
        public float TrayBand => _trayBand;
        public float BoosterBand => _boosterBand;
        public float SideMargin => _sideMargin;
        public float MaxTileWidthShare => _maxTileWidthShare;
        public Color Background => _background;
        public Color TileFace => _tileFace;
        public Color TileBack => _tileBack;
        public Color Shadow => _shadow;
        public Color TrayPanel => _trayPanel;
        public Color TraySlot => _traySlot;
        public Color Ice => _ice;
        public Color Lock => _lock;
    }
}
