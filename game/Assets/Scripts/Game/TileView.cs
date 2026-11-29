using UnityEngine;

namespace TileMatch.Game
{
    /// <summary>
    /// Отображение одной плитки: лицо, тень, иконка, лёд, замок. Только показывает состояние —
    /// правила в Core. Свой лёгкий твинер по каналам (движение+размер, яркость, подъём, тряска, переворот, сгорание):
    /// поля-структуры без аллокаций; Update включён только пока идёт анимация.
    /// </summary>
    public sealed class TileView : MonoBehaviour
    {
        private struct Channel
        {
            public bool Active;
            public float Start;
            public float Duration;

            public float Progress(float now) => Duration <= 0f ? 1f : Mathf.Clamp01((now - Start) / Duration);
            public bool Started(float now) => now >= Start;
        }

        private SpriteRenderer _shadow;
        private SpriteRenderer _face;
        private SpriteRenderer _icon;
        private SpriteRenderer _ice;
        private SpriteRenderer _lock;
        private SpriteRenderer _lockKey;
        private Transform _transform;
        private StubSprites _sprites;
        private ViewSettings _settings;

        private Color _faceColor;
        private Color _iconColor;
        private Sprite _iconSprite;
        private Color _kindColor;
        private float _iconScale = 0.62f;
        private Color _faceUpColor;
        private Color _backColor;
        private bool _faceDown;

        // Текущая поза
        private Vector3 _position;
        private float _size = 1f;
        private float _brightness = 1f;
        private float _lift = 1f;
        private float _burnScale = 1f;
        private float _alpha = 1f;
        private float _flipX = 1f;
        private Vector3 _shakeOffset;

        // Каналы
        private Channel _move;
        private Vector3 _moveFrom, _moveTo;
        private float _sizeFrom, _sizeTo;
        private Channel _bright;
        private float _brightFrom, _brightTo;
        private Channel _liftCh;
        private float _liftFrom;
        private Channel _shake;
        private Channel _flip;
        private bool _flipSwapped;
        private Channel _burn;

        public int Tile { get; private set; }
        public Vector3 TargetPosition => _move.Active ? _moveTo : _position;
        public float MoveEndTime => _move.Active ? _move.Start + _move.Duration : 0f;

        public void Init(StubSprites sprites, ViewSettings settings)
        {
            _sprites = sprites;
            _settings = settings;
            _transform = transform;
            _shadow = CreateLayer("Shadow", sprites.Face);
            _face = CreateLayer("Face", sprites.Face);
            _icon = CreateLayer("Icon", null);
            _ice = CreateLayer("Ice", sprites.Ice);
            _lock = CreateLayer("Lock", sprites.Lock);
            _lockKey = CreateLayer("LockKey", null);
            _icon.transform.localScale = new Vector3(0.62f, 0.62f, 1f);
            _lock.transform.localScale = new Vector3(0.42f, 0.42f, 1f);
            _lock.transform.localPosition = new Vector3(-0.26f, -0.26f, 0f);
            _lockKey.transform.localScale = new Vector3(0.3f, 0.3f, 1f);
            _lockKey.transform.localPosition = new Vector3(0.28f, 0.28f, 0f);
            _shadow.transform.localPosition = new Vector3(settings.ShadowOffset.x, settings.ShadowOffset.y, 0f);
            enabled = false;
        }

        private SpriteRenderer CreateLayer(string name, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = sprite;
            return r;
        }

        /// <summary>Привязать к плитке уровня (при загрузке уровня, не горячий путь).</summary>
        /// <summary>Привязать к плитке уровня с видом kind в оформлении skin (при загрузке уровня, не горячий путь).</summary>
        public void Bind(int tile, int kind, bool faceDown, bool ice, int lockKeyKind, LevelSkin skin)
        {
            Tile = tile;
            _iconSprite = skin.KindIcons[kind];
            _kindColor = skin.KindColors[kind];
            _iconScale = skin.KindIconScale[kind];
            _faceUpColor = skin.TileFace;
            _backColor = skin.TileBack;
            _faceDown = faceDown;
            _ice.enabled = ice;
            _lock.enabled = lockKeyKind >= 0;
            _lockKey.enabled = lockKeyKind >= 0;
            if (lockKeyKind >= 0)
            {
                _lockKey.sprite = skin.KindIcons[lockKeyKind];
                _lockKey.color = skin.KindColors[lockKeyKind];
                float keyScale = skin.KindIconScale[lockKeyKind] * 0.45f; // иконка ключа на замке — меньше основной
                _lockKey.transform.localScale = new Vector3(keyScale, keyScale, 1f);
            }
            _lock.color = _settings.Lock;
            _ice.color = _settings.Ice;
            _shadow.color = _settings.Shadow;

            _move = default;
            _bright = default;
            _liftCh = default;
            _shake = default;
            _flip = default;
            _burn = default;
            _lift = 1f;
            _burnScale = 1f;
            _alpha = 1f;
            _flipX = 1f;
            _shakeOffset = Vector3.zero;
            _brightness = 1f;
            gameObject.SetActive(true);
            enabled = false;
            ApplyFaceSprites();
            Apply();
        }

        public void SetSortingBase(int order)
        {
            _shadow.sortingOrder = order;
            _face.sortingOrder = order + 1;
            _icon.sortingOrder = order + 2;
            _ice.sortingOrder = order + 3;
            _lock.sortingOrder = order + 4;
            _lockKey.sortingOrder = order + 5;
        }

        public void SetShadowVisible(bool visible) => _shadow.enabled = visible;

        /// <summary>Мгновенно поставить в позицию.</summary>
        public void Place(Vector3 position, float size)
        {
            _move.Active = false;
            _position = position;
            _size = size;
            Apply();
        }

        public void SetBrightnessImmediate(float brightness)
        {
            _bright.Active = false;
            _brightness = brightness;
            Apply();
        }

        /// <summary>Переместить с изменением размера. Заменяет текущее движение.</summary>
        public void MoveTo(Vector3 position, float size, float delay, float duration)
        {
            float now = Time.time;
            if (_move.Active && delay > 0f)
            {
                // Плитка ещё летит: не замораживаем её на время задержки, а ведём плавно к новой цели.
                duration += delay;
                delay = 0f;
            }
            _moveFrom = _position;
            _sizeFrom = _size;
            _moveTo = position;
            _sizeTo = size;
            _move.Active = true;
            _move.Start = now + delay;
            _move.Duration = duration;
            Run();
        }

        public void AnimateBrightness(float target, float duration)
        {
            _brightFrom = _brightness;
            _brightTo = target;
            _bright.Active = true;
            _bright.Start = Time.time;
            _bright.Duration = duration;
            Run();
        }

        /// <summary>Мгновенный отклик: плитка «поднимается» в кадре тапа и опускается за duration.</summary>
        public void Lift(float scale, float duration)
        {
            _lift = scale;
            _liftFrom = scale;
            _liftCh.Active = true;
            _liftCh.Start = Time.time;
            _liftCh.Duration = duration;
            Run();
            Apply();
        }

        public void Shake(float duration)
        {
            _shake.Active = true;
            _shake.Start = Time.time;
            _shake.Duration = duration;
            Run();
            Apply();
        }

        /// <summary>Переворот «?» лицом вверх: сжатие по X, смена рубашки на лицо, разжатие.</summary>
        public void FlipFaceUp(float duration)
        {
            _flip.Active = true;
            _flip.Start = Time.time;
            _flip.Duration = duration;
            _flipSwapped = false;
            Run();
        }

        public void HideIce()
        {
            _ice.enabled = false;
            Lift(1.08f, 0.15f);
        }

        /// <summary>«Отмена» разбития льда: лёд возвращается.</summary>
        public void ShowIce()
        {
            _ice.enabled = true;
            Lift(1.06f, 0.15f);
        }

        /// <summary>
        /// «Перемешать»: у плитки новый вид. Лицевая плитка переворачивается и показывает новую иконку;
        /// «?» рубашкой вверх остаётся рубашкой (новый вид запоминается до переворота).
        /// </summary>
        public void ChangeKind(Sprite icon, Color color, float scale, float duration)
        {
            _iconSprite = icon;
            _kindColor = color;
            _iconScale = scale;
            if (!_faceDown) FlipFaceUp(duration);
        }

        /// <summary>Иконка, которую сейчас показывает плитка (для тестов).</summary>
        public Sprite ShownIcon => _faceDown ? null : _iconSprite;

        public void HideLock()
        {
            _lock.enabled = false;
            _lockKey.enabled = false;
            Lift(1.08f, 0.2f);
        }

        /// <summary>Сгорание: вспышка и исчезновение; в конце объект выключается.</summary>
        public void Burn(float delay, float duration)
        {
            _burn.Active = true;
            _burn.Start = Time.time + delay;
            _burn.Duration = duration;
            Run();
        }

        public void Hide()
        {
            enabled = false;
            gameObject.SetActive(false);
        }

        private void Run()
        {
            if (!enabled) enabled = true;
        }

        private void Update() => Tick(Time.time);

        /// <summary>Кадр анимации. Вызывается из Update; открыт для замера аллокаций в тестах.</summary>
        public void Tick(float now)
        {
            if (!enabled) return;
            bool any = false;

            if (_move.Active && _move.Started(now))
            {
                float t = EaseInOut(_move.Progress(now));
                _position = Vector3.LerpUnclamped(_moveFrom, _moveTo, t);
                _size = Mathf.LerpUnclamped(_sizeFrom, _sizeTo, t);
                if (t >= 1f) _move.Active = false;
            }
            else if (_move.Active)
            {
                // Ждём задержку — от позиции, где плитка стоит сейчас.
                _moveFrom = _position;
                _sizeFrom = _size;
            }
            any |= _move.Active;

            if (_bright.Active)
            {
                float t = _bright.Progress(now);
                _brightness = Mathf.Lerp(_brightFrom, _brightTo, t);
                if (t >= 1f) _bright.Active = false;
                any |= _bright.Active;
            }

            if (_liftCh.Active)
            {
                float t = _liftCh.Progress(now);
                _lift = Mathf.Lerp(_liftFrom, 1f, t * t);
                if (t >= 1f) _liftCh.Active = false;
                any |= _liftCh.Active;
            }

            if (_shake.Active)
            {
                float t = _shake.Progress(now);
                float amp = 0.06f * _size * (1f - t);
                _shakeOffset = new Vector3(Mathf.Sin(t * 40f) * amp, 0f, 0f);
                if (t >= 1f)
                {
                    _shake.Active = false;
                    _shakeOffset = Vector3.zero;
                }
                any |= _shake.Active;
            }

            if (_flip.Active)
            {
                float t = _flip.Progress(now);
                if (t < 0.5f)
                {
                    _flipX = 1f - t * 2f;
                }
                else
                {
                    if (!_flipSwapped)
                    {
                        _flipSwapped = true;
                        _faceDown = false;
                        ApplyFaceSprites();
                    }
                    _flipX = (t - 0.5f) * 2f;
                }
                if (t >= 1f)
                {
                    _flip.Active = false;
                    _flipX = 1f;
                }
                any |= _flip.Active;
            }

            if (_burn.Active && _burn.Started(now))
            {
                float t = _burn.Progress(now);
                _burnScale = t < 0.35f ? 1f + 0.3f * (t / 0.35f) : 1.3f * (1f - (t - 0.35f) / 0.65f);
                _alpha = t < 0.35f ? 1f : 1f - (t - 0.35f) / 0.65f;
                if (t >= 1f)
                {
                    _burn.Active = false;
                    Apply();
                    Hide();
                    return;
                }
            }
            any |= _burn.Active;

            Apply();
            if (!any) enabled = false;
        }

        private void ApplyFaceSprites()
        {
            if (_faceDown)
            {
                _faceColor = _backColor;
                _icon.sprite = _sprites.Back;
                _icon.transform.localScale = new Vector3(0.62f, 0.62f, 1f);
                _iconColor = new Color(1f, 1f, 1f, 0.85f);
            }
            else
            {
                _faceColor = _faceUpColor;
                _icon.sprite = _iconSprite;
                _icon.transform.localScale = new Vector3(_iconScale, _iconScale, 1f);
                _iconColor = _kindColor;
            }
        }

        private void Apply()
        {
            float s = _size * _lift * _burnScale;
            _transform.localPosition = _position + _shakeOffset;
            _transform.localScale = new Vector3(s * _flipX, s, 1f);
            float b = _brightness;
            _face.color = new Color(_faceColor.r * b, _faceColor.g * b, _faceColor.b * b, _alpha);
            _icon.color = new Color(_iconColor.r * b, _iconColor.g * b, _iconColor.b * b, _iconColor.a * _alpha);
            Color sh = _settings.Shadow;
            _shadow.color = new Color(sh.r, sh.g, sh.b, sh.a * _alpha);
        }

        private static float EaseInOut(float t) => t < 0.5f ? 2f * t * t : 1f - 2f * (1f - t) * (1f - t);
    }
}
