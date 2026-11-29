using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace TileMatch.Game
{
    /// <summary>
    /// Интерфейс прототипа на uGUI, собирается кодом: номер уровня сверху, панель бустеров под лотком,
    /// экран переполнения (второй шанс, «+1 слот», «Сдаться») и экран-заглушка победы/проигрыша.
    /// Все элементы внутри безопасной зоны. Только показывает и передаёт нажатия: правила — в Core.
    /// </summary>
    public sealed class HudView : MonoBehaviour
    {
        /// <summary>Кнопки бустеров по порядку BoosterId: Undo, Shuffle, Hint, ExtraSlot.</summary>
        public const int BoosterCount = 4;
        private static readonly string[] Digits = { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9", "9+" };

        private RectTransform _safeArea;
        private Canvas _canvas;
        private Text _levelLabel;
        private GameObject _resultScreen;
        private Text _resultTitle;
        private Text _resultDetails;
        private Button _nextButton;
        private Button _retryButton;
        private Font _font;
        private Rect _appliedSafeArea;
        private Rect? _safeAreaOverride;
        private Vector2 _screenOverride;

        private RectTransform _boosterPanel;
        private readonly Button[] _boosterButtons = new Button[BoosterCount];
        private readonly Text[] _boosterCounters = new Text[BoosterCount];
        private readonly CanvasGroup[] _boosterGroups = new CanvasGroup[BoosterCount];
        private readonly Image[] _boosterBackgrounds = new Image[BoosterCount];
        private readonly Image[] _boosterIcons = new Image[BoosterCount];
        private readonly System.Collections.Generic.List<PressFeedback> _feedbacks = new System.Collections.Generic.List<PressFeedback>();

        private static readonly Color ActiveFace = new Color(0.98f, 0.95f, 0.86f);
        private static readonly Color ActiveIcon = new Color(0.16f, 0.27f, 0.42f);
        private static readonly Color InactiveFace = new Color(0.55f, 0.57f, 0.62f);
        private static readonly Color InactiveIcon = new Color(0.36f, 0.38f, 0.43f);

        /// <summary>Отклики кнопок на нажатие (для замера кадров в тестах).</summary>
        public System.Collections.Generic.IReadOnlyList<PressFeedback> PressFeedbacks => _feedbacks;

        private GameObject _overflowScreen;
        private Button _secondChanceButton;
        private Button _overflowExtraSlotButton;
        private Button _giveUpButton;

        public Button GetBoosterButton(int booster) => _boosterButtons[booster];
        public Text GetBoosterCounter(int booster) => _boosterCounters[booster];
        public Button SecondChanceButton => _secondChanceButton;
        public Button OverflowExtraSlotButton => _overflowExtraSlotButton;
        public Button GiveUpButton => _giveUpButton;
        public Button RetryButton => _retryButton;
        public bool OverflowVisible => _overflowScreen.activeSelf;
        public bool ResultVisible => _resultScreen.activeSelf;
        /// <summary>Открыт модальный экран — тапы по полю не принимаются.</summary>
        public bool ModalVisible => _resultScreen.activeSelf || _overflowScreen.activeSelf;
        public string ResultTitle => _resultTitle.text;

        public void Init(Action onNext, Action onRetry) => Init(onNext, onRetry, null, 0.1f, null, null, null, null);

        public void Init(Action onNext, Action onRetry, StubSprites sprites, float boosterBand, Action<int> onBooster,
            Action onSecondChance, Action onOverflowExtraSlot, Action onGiveUp)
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
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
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

            BuildBoosterPanel(sprites, boosterBand, onBooster);
            BuildOverflowScreen(canvasGo.transform, onSecondChance, onOverflowExtraSlot, onGiveUp);

            // Экран результата: затемнение на весь экран и панель с кнопками (поверх всего).
            _resultScreen = new GameObject("Result");
            _resultScreen.transform.SetParent(canvasGo.transform, false);
            Stretch(_resultScreen.AddComponent<RectTransform>());
            _resultScreen.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

            var panel = NewRect("Panel", _resultScreen.transform);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(820f, 760f);
            panel.gameObject.AddComponent<Image>().color = new Color(0.98f, 0.95f, 0.86f);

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

        private void BuildBoosterPanel(StubSprites sprites, float boosterBand, Action<int> onBooster)
        {
            _boosterPanel = NewRect("Boosters", _safeArea);
            _boosterPanel.anchorMin = new Vector2(0f, 0f);
            _boosterPanel.anchorMax = new Vector2(1f, boosterBand);
            _boosterPanel.offsetMin = Vector2.zero;
            _boosterPanel.offsetMax = Vector2.zero;
            Sprite[] icons = sprites != null
                ? new[] { sprites.UndoIcon, sprites.ShuffleIcon, sprites.HintIcon, sprites.ExtraSlotIcon }
                : new Sprite[BoosterCount];
            for (int i = 0; i < BoosterCount; i++)
            {
                int index = i;
                var cell = NewRect("Booster" + i, _boosterPanel);
                cell.anchorMin = new Vector2(i / (float)BoosterCount, 0f);
                cell.anchorMax = new Vector2((i + 1) / (float)BoosterCount, 1f);
                cell.offsetMin = Vector2.zero;
                cell.offsetMax = Vector2.zero;

                var buttonRect = NewRect("Button", cell);
                buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
                buttonRect.sizeDelta = new Vector2(170f, 150f);
                var bg = buttonRect.gameObject.AddComponent<Image>();
                bg.sprite = sprites?.Slot;
                bg.color = new Color(0.98f, 0.95f, 0.86f);
                var button = buttonRect.gameObject.AddComponent<Button>();
                button.targetGraphic = bg;
                // Без ColorTint: смена состояния запускает в uGUI корутину-твин (аллокация). Отклик — PressFeedback,
                // недоступность — серые подложка и иконка (SetBooster).
                button.transition = Selectable.Transition.None;
                AddFeedback(button);
                _boosterBackgrounds[i] = bg;
                if (onBooster != null) button.onClick.AddListener(() => onBooster(index));
                _boosterButtons[i] = button;
                _boosterGroups[i] = buttonRect.gameObject.AddComponent<CanvasGroup>();

                var icon = NewRect("Icon", buttonRect);
                icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0.5f);
                icon.sizeDelta = new Vector2(100f, 100f);
                var iconImage = icon.gameObject.AddComponent<Image>();
                iconImage.sprite = icons[i];
                iconImage.color = new Color(0.16f, 0.27f, 0.42f);
                iconImage.raycastTarget = false;
                _boosterIcons[i] = iconImage;

                var badge = NewRect("Badge", buttonRect);
                badge.anchorMin = badge.anchorMax = new Vector2(1f, 1f);
                badge.sizeDelta = new Vector2(64f, 64f);
                badge.anchoredPosition = new Vector2(-8f, -8f);
                var badgeImage = badge.gameObject.AddComponent<Image>();
                badgeImage.sprite = sprites?.Circle;
                badgeImage.color = new Color(0.8f, 0.1f, 0.18f);
                badgeImage.raycastTarget = false;
                var counter = NewText("Count", badge, 38, FontStyle.Bold, Color.white);
                Stretch(counter.rectTransform);
                counter.raycastTarget = false;
                _boosterCounters[i] = counter;
            }
        }

        private void BuildOverflowScreen(Transform canvas, Action onSecondChance, Action onExtraSlot, Action onGiveUp)
        {
            _overflowScreen = new GameObject("Overflow");
            _overflowScreen.transform.SetParent(canvas, false);
            Stretch(_overflowScreen.AddComponent<RectTransform>());
            _overflowScreen.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

            var panel = NewRect("Panel", _overflowScreen.transform);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(820f, 900f);
            panel.gameObject.AddComponent<Image>().color = new Color(0.98f, 0.95f, 0.86f);

            var title = NewText("Title", panel, 84, FontStyle.Bold, new Color(0.2f, 0.2f, 0.25f));
            title.text = "Лоток заполнен";
            Place(title.rectTransform, new Vector2(0f, 330f), new Vector2(780f, 140f));
            var details = NewText("Details", panel, 44, FontStyle.Normal, new Color(0.3f, 0.3f, 0.35f));
            details.text = "Спасти партию?";
            Place(details.rectTransform, new Vector2(0f, 220f), new Vector2(760f, 90f));

            // Пока бесплатно. Здесь будет rewarded-реклама или монеты — решение по открытому вопросу 10 (§18 схемы уровня).
            _secondChanceButton = NewButton("SecondChance", panel, "Второй шанс", new Vector2(0f, 60f), new Color(0.2f, 0.6f, 0.3f));
            _overflowExtraSlotButton = NewButton("ExtraSlot", panel, "+1 слот", new Vector2(0f, -100f), new Color(0.25f, 0.45f, 0.75f));
            _giveUpButton = NewButton("GiveUp", panel, "Сдаться", new Vector2(0f, -280f), new Color(0.55f, 0.55f, 0.6f));
            if (onSecondChance != null) _secondChanceButton.onClick.AddListener(() => onSecondChance());
            if (onExtraSlot != null) _overflowExtraSlotButton.onClick.AddListener(() => onExtraSlot());
            if (onGiveUp != null) _giveUpButton.onClick.AddListener(() => onGiveUp());
            _overflowScreen.SetActive(false);
        }

        /// <summary>Подогнать панель под безопасную зону (вырезы, жесты). Дёшево, если зона не менялась.</summary>
        public void ApplySafeArea()
        {
            Rect safe = _safeAreaOverride ?? Screen.safeArea;
            float w = _safeAreaOverride.HasValue ? _screenOverride.x : Screen.width;
            float h = _safeAreaOverride.HasValue ? _screenOverride.y : Screen.height;
            if (safe == _appliedSafeArea || w <= 0 || h <= 0) return;
            _appliedSafeArea = safe;
            _safeArea.anchorMin = new Vector2(safe.xMin / w, safe.yMin / h);
            _safeArea.anchorMax = new Vector2(safe.xMax / w, safe.yMax / h);
            _safeArea.offsetMin = Vector2.zero;
            _safeArea.offsetMax = Vector2.zero;
        }

        /// <summary>Рисовать интерфейс в камеру (снимки экрана в тестах): screen — размер цели рендера, safe — безопасная зона.</summary>
        public void RenderToCamera(Camera camera, Vector2 screen, Rect safe)
        {
            _canvas.renderMode = RenderMode.ScreenSpaceCamera;
            _canvas.worldCamera = camera;
            _canvas.planeDistance = 1f;
            _canvas.sortingOrder = 30000; // поверх спрайтов: в 2D-рендерере порядок задаёт sortingOrder, а не глубина
            _screenOverride = screen;
            _safeAreaOverride = safe;
            _appliedSafeArea = default;
            ApplySafeArea();
        }

        public void SetLevelLabel(string text) => _levelLabel.text = text;

        /// <summary>Счётчик и доступность кнопки бустера. Без аллокаций: строки счётчика заготовлены.</summary>
        public void SetBooster(int booster, int count, bool interactable)
        {
            string text = Digits[Mathf.Clamp(count, 0, Digits.Length - 1)];
            if (!ReferenceEquals(_boosterCounters[booster].text, text)) _boosterCounters[booster].text = text;
            if (_boosterButtons[booster].interactable != interactable)
            {
                _boosterButtons[booster].interactable = interactable;
                _boosterGroups[booster].alpha = interactable ? 1f : 0.75f;
                _boosterBackgrounds[booster].color = interactable ? ActiveFace : InactiveFace;
                _boosterIcons[booster].color = interactable ? ActiveIcon : InactiveIcon;
            }
        }

        public void ShowOverflow(bool canSecondChance, bool canExtraSlot)
        {
            _secondChanceButton.gameObject.SetActive(canSecondChance);
            _overflowExtraSlotButton.gameObject.SetActive(canExtraSlot);
            _overflowScreen.SetActive(true);
        }

        public void HideOverflow() => _overflowScreen.SetActive(false);

        public void ShowResult(bool won)
        {
            _overflowScreen.SetActive(false);
            _resultTitle.text = won ? "Победа" : "Проигрыш";
            _resultDetails.text = won ? "Поле очищено" : "Партия проиграна";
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

        // ------------------------------------------------------------ построение

        private void AddFeedback(Button button)
        {
            var feedback = button.gameObject.AddComponent<PressFeedback>();
            feedback.Init(button);
            _feedbacks.Add(feedback);
        }

        public PressFeedback GetBoosterFeedback(int booster) => _boosterButtons[booster].GetComponent<PressFeedback>();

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
            button.transition = Selectable.Transition.None;
            AddFeedback(button);
            var text = NewText("Label", r, 60, FontStyle.Bold, Color.white);
            Stretch(text.rectTransform);
            text.raycastTarget = false;
            text.text = label;
            return button;
        }
    }
}
