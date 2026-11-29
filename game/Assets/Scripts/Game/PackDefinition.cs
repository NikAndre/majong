using System;
using TileMatch.Core.Icons;
using UnityEngine;

namespace TileMatch.Game
{
    /// <summary>
    /// Пак в игре: то, что импортёр (TileMatch.Editor, PackImporter) собрал из pack.json и папки пака
    /// (docs/specs/pack-manifest.md §7). Руками не правится — пересоздаётся импортёром.
    /// Движок знает только эти поля, а не содержимое конкретного пака.
    /// </summary>
    public sealed class PackDefinition : ScriptableObject
    {
        [Serializable]
        public struct Icon
        {
            public string Id;
            public string Hue;
            public Sprite Sprite;
        }

        [SerializeField] private string _id;
        [SerializeField] private int _revision;
        [SerializeField] private string _titleRu;
        [SerializeField] private string _contentHash;

        [Header("Палитра по ролям")]
        [SerializeField] private Color _primary;
        [SerializeField] private Color _secondary;
        [SerializeField] private Color _accent;
        [SerializeField] private Color _light;
        [SerializeField] private Color _dark;

        [Header("Плитка и лоток")]
        [SerializeField] private Color _tileFace;
        [SerializeField] private bool _hasTileEdge;
        [SerializeField] private Color _tileEdge;
        [SerializeField] private bool _tileGlow;
        [SerializeField] private Color _trayColor;
        [SerializeField] private Color _traySlotColor;
        [SerializeField] private Sprite _trayDecoration;
        [SerializeField] private bool _trayGlow;

        [Header("Иконки в порядке манифеста")]
        [SerializeField] private Icon[] _icons = Array.Empty<Icon>();

        [Header("Фон")]
        [Tooltip("null — фона ещё нет (прототип): рисуется однотонный palette.dark.")]
        [SerializeField] private Sprite _background;
        [SerializeField] private string _particlesPreset;
        [SerializeField] private Color _particlesColor;
        [SerializeField] private float _particlesDensity = 1f;

        public string Id => _id;
        public int Revision => _revision;
        public string TitleRu => _titleRu;
        public string ContentHash => _contentHash;
        public Color Primary => _primary;
        public Color Secondary => _secondary;
        public Color Accent => _accent;
        public Color Light => _light;
        public Color Dark => _dark;
        public Color TileFace => _tileFace;
        public bool HasTileEdge => _hasTileEdge;
        public Color TileEdge => _tileEdge;
        public bool TileGlow => _tileGlow;
        public Color TrayColor => _trayColor;
        public Color TraySlotColor => _traySlotColor;
        public Sprite TrayDecoration => _trayDecoration;
        public bool TrayGlow => _trayGlow;
        public Icon[] Icons => _icons;
        public Sprite Background => _background;
        public string ParticlesPreset => _particlesPreset;
        public Color ParticlesColor => _particlesColor;
        public float ParticlesDensity => _particlesDensity;

        /// <summary>Иконки для Core (§4.2): id и группа оттенка в порядке манифеста.</summary>
        public PackIcon[] ToPackIcons()
        {
            var result = new PackIcon[_icons.Length];
            for (int i = 0; i < result.Length; i++) result[i] = new PackIcon(_icons[i].Id, _icons[i].Hue);
            return result;
        }

        public Sprite FindIcon(string id)
        {
            for (int i = 0; i < _icons.Length; i++)
            {
                if (_icons[i].Id == id) return _icons[i].Sprite;
            }
            return null;
        }

#if UNITY_EDITOR
        /// <summary>Заполнение импортёром (только редактор).</summary>
        public void EditorFill(string id, int revision, string titleRu, string contentHash,
            Color primary, Color secondary, Color accent, Color light, Color dark,
            Color tileFace, bool hasTileEdge, Color tileEdge, bool tileGlow,
            Color trayColor, Color traySlotColor, Sprite trayDecoration, bool trayGlow,
            Icon[] icons, Sprite background, string particlesPreset, Color particlesColor, float particlesDensity)
        {
            _id = id;
            _revision = revision;
            _titleRu = titleRu;
            _contentHash = contentHash;
            _primary = primary;
            _secondary = secondary;
            _accent = accent;
            _light = light;
            _dark = dark;
            _tileFace = tileFace;
            _hasTileEdge = hasTileEdge;
            _tileEdge = tileEdge;
            _tileGlow = tileGlow;
            _trayColor = trayColor;
            _traySlotColor = traySlotColor;
            _trayDecoration = trayDecoration;
            _trayGlow = trayGlow;
            _icons = icons;
            _background = background;
            _particlesPreset = particlesPreset;
            _particlesColor = particlesColor;
            _particlesDensity = particlesDensity;
        }
#endif
    }
}
