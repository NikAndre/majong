using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TileMatch.Game
{
    /// <summary>
    /// Отклик кнопки на нажатие без аллокаций: при нажатии кнопка сжимается, при отпускании пружинит обратно
    /// (лёгкий перелёт за 1,0). Замена ColorTint, который при смене состояния запускает в uGUI корутину-твин.
    /// Компонент всегда включён (выключенный не получает события указателя), анимация — по флагу.
    /// </summary>
    public sealed class PressFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private const float PressedScale = 0.88f;
        private const float PressDuration = 0f; // сжатие мгновенно — отклик в кадре нажатия
        private const float ReleaseDuration = 0.22f;

        private RectTransform _rect;
        private Selectable _selectable;
        private float _from = 1f;
        private float _to = 1f;
        private float _start;
        private float _duration;
        private bool _spring;
        private bool _pressed;
        private bool _animating;

        /// <summary>Текущий масштаб (для тестов).</summary>
        public float Scale { get; private set; } = 1f;

        public void Init(Selectable selectable)
        {
            _rect = (RectTransform)transform;
            _selectable = selectable;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_selectable != null && !_selectable.IsInteractable()) return;
            _pressed = true;
            Animate(PressedScale, PressDuration, false);
        }

        public void OnPointerUp(PointerEventData eventData) => Release();

        public void OnPointerExit(PointerEventData eventData) => Release();

        private void Release()
        {
            if (!_pressed) return;
            _pressed = false;
            Animate(1f, ReleaseDuration, true);
        }

        private void Animate(float to, float duration, bool spring)
        {
            _from = Scale;
            _to = to;
            _start = Time.unscaledTime;
            _duration = duration;
            _spring = spring;
            _animating = true;
            Tick(_start); // отклик в кадре нажатия
        }

        private void Update() => Tick(Time.unscaledTime);

        /// <summary>Кадр анимации (открыт для замера аллокаций в тестах).</summary>
        public void Tick(float now)
        {
            if (!_animating) return;
            float t = _duration <= 0f ? 1f : Mathf.Clamp01((now - _start) / _duration);
            // Пружина: ease-out с перелётом ~6 % и возвратом к цели.
            float k = _spring ? 1f + 2.2f * Mathf.Pow(t - 1f, 3f) + 1.2f * Mathf.Pow(t - 1f, 2f) : 1f - (1f - t) * (1f - t);
            Scale = Mathf.LerpUnclamped(_from, _to, k);
            _rect.localScale = new Vector3(Scale, Scale, 1f);
            if (t >= 1f)
            {
                Scale = _to;
                _rect.localScale = new Vector3(Scale, Scale, 1f);
                _animating = false;
            }
        }
    }
}
