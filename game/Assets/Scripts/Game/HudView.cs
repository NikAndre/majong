using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace TileMatch.Game
{
    /// <summary>
    /// Интерфейс прототипа на uGUI, собирается кодом: номер уровня сверху и экран-заглушка победы/проигрыша.
    /// Все элементы внутри безопасной зоны. Текстовых окон обучения нет — только этот экран результата.
    /// </summary>
    public sealed class HudView : MonoBehaviour
    {
        private RectTransform _safeArea;
        private Text _levelLabel;
        private GameObject _resultScreen;
        private Text _resultTitle;
        private Text _resultDetails;
        private Button _nextButton;
        private Button _retryButton;
        private Font _font;
        private Rect _appliedSafeArea;

        public void Init(Action onNext, Action onRetry)
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>(); // при AddComponent назначаются действия по умолчанию
            }

            var canvasGo = new GameObject("Canvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            _safeArea = NewRect("SafeArea", canvasGo.transform);
            Stretch(_safeArea);

            _levelLabel = NewText("Level", _safeArea, 64, FontStyle.Bold, Color.white);
            var lr = _levelLabel.rectTransform;
            lr.anchorMin = new Vector2(0f, 1f);
            lr.anchorMax = new Vector2(1f, 1f);
            lr.pivot = new Vector2(0.5f, 1f);
            lr.sizeDelta = new Vector2(0f, 140f);
            lr.anchoredPosition = Vector2.zero;
            _levelLabel.raycastTarget = false;

            // Экран результата: затемнение на весь экран и панель с кнопками.
            _resultScreen = new GameObject("Result");
            _resultScreen.transform.SetParent(canvasGo.transform, false);
            var dimRect = _resultScreen.AddComponent<RectTransform>();
            Stretch(dimRect);
            var dim = _resultScreen.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.6f);

            var panel = NewRect("Panel", _resultScreen.transform);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(820f, 760f);
            var panelImage = panel.gameObject.AddComponent<Image>();
            panelImage.color = new Color(0.98f, 0.95f, 0.86f);

            _resultTitle = NewText("Title", panel, 110, FontStyle.Bold, new Color(0.2f, 0.2f, 0.25f));
            Place(_resultTitle.rectTransform, new Vector2(0f, 220f), new Vector2(780f, 180f));
            _resultDetails = NewText("Details", panel, 46, FontStyle.Normal, new Color(0.3f, 0.3f, 0.35f));
            Place(_resultDetails.rectTransform, new Vector2(0f, 70f), new Vector2(760f, 140f));

            _nextButton = NewButton("Next", panel, "Дальше", new Vector2(0f, -110f), new Color(0.2f, 0.6f, 0.3f));
            _retryButton = NewButton("Retry", panel, "Заново", new Vector2(0f, -260f), new Color(0.25f, 0.45f, 0.75f));
            _nextButton.onClick.AddListener(() => onNext());
            _retryButton.onClick.AddListener(() => onRetry());

            _resultScreen.SetActive(false);
            ApplySafeArea();
        }

        /// <summary>Подогнать панель под безопасную зону (вырезы, жесты). Дёшево, если зона не менялась.</summary>
        public void ApplySafeArea()
        {
            Rect safe = Screen.safeArea;
            if (safe == _appliedSafeArea || Screen.width <= 0 || Screen.height <= 0) return;
            _appliedSafeArea = safe;
            _safeArea.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            _safeArea.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
            _safeArea.offsetMin = Vector2.zero;
            _safeArea.offsetMax = Vector2.zero;
        }

        public void SetLevelLabel(string text) => _levelLabel.text = text;

        public void ShowResult(bool won)
        {
            _resultTitle.text = won ? "Победа" : "Проигрыш";
            _resultDetails.text = won ? "Поле очищено" : "Лоток заполнен";
            _nextButton.gameObject.SetActive(won);
            _resultScreen.SetActive(true);
        }

        public void ShowError(string details)
        {
            _resultTitle.text = "Уровень не загружается";
            _resultDetails.text = details;
            _nextButton.gameObject.SetActive(true);
            _resultScreen.SetActive(true);
        }

        public void HideResult() => _resultScreen.SetActive(false);

        public bool ResultVisible => _resultScreen.activeSelf;

        // ------------------------------------------------------------ построение

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.AddComponent<RectTransform>();
        }

        private static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
        }

        private static void Place(RectTransform r, Vector2 position, Vector2 size)
        {
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = position;
            r.sizeDelta = size;
        }

        private Text NewText(string name, Transform parent, int size, FontStyle style, Color color)
        {
            var r = NewRect(name, parent);
            var t = r.gameObject.AddComponent<Text>();
            t.font = _font;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private Button NewButton(string name, Transform parent, string label, Vector2 position, Color color)
        {
            var r = NewRect(name, parent);
            Place(r, position, new Vector2(560f, 130f));
            var image = r.gameObject.AddComponent<Image>();
            image.color = color;
            var button = r.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var text = NewText("Label", r, 60, FontStyle.Bold, Color.white);
            Stretch(text.rectTransform);
            text.raycastTarget = false;
            text.text = label;
            return button;
        }
    }
}
