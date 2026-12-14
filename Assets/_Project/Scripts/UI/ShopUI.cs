using System.Collections.Generic;
using Colosseum.Player;
using Colosseum.Shop;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Colosseum.UI
{
    /// <summary>
    /// Displays the 4-card Lobby Shop UI driven by ShopManager.
    /// Automatically builds a clean retro Canvas UI at runtime if no custom panel is wired.
    /// </summary>
    public class ShopUI : MonoBehaviour
    {
        private sealed class CardWidgets
        {
            public GameObject Root;
            public Image AccentBar;
            public Text CategoryText;
            public Text TitleText;
            public Text DescriptionText;
            public Button BuyButton;
            public Image BuyButtonImage;
            public Text BuyButtonText;
        }

        [Header("References")]
        [SerializeField] private ShopManager shopManager;

        [Header("Layout")]
        [SerializeField] private int cardCount = 4;

        private GameObject _shopPanel;
        private Text _goldText;
        private Text _statusText;
        private Button _rerollButton;
        private Text _rerollText;
        private Font _font;

        private readonly List<CardWidgets> _cards = new();
        private PlayerWallet _boundWallet;

        private void Awake()
        {
            if (shopManager == null)
            {
                shopManager = FindAnyObjectByType<ShopManager>();
            }

            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EnsureEventSystem();
            BuildRuntimeUI();
            SetPanelVisible(false);
        }

        private void OnEnable()
        {
            if (shopManager == null)
            {
                shopManager = FindAnyObjectByType<ShopManager>();
            }

            if (shopManager != null)
            {
                shopManager.OnShopOpened += HandleShopOpened;
                shopManager.OnShopClosed += HandleShopClosed;
                shopManager.OnOffersUpdated += RefreshUI;
            }
        }

        private void OnDisable()
        {
            if (shopManager != null)
            {
                shopManager.OnShopOpened -= HandleShopOpened;
                shopManager.OnShopClosed -= HandleShopClosed;
                shopManager.OnOffersUpdated -= RefreshUI;
            }

            UnbindWallet();
        }

        private void HandleShopOpened()
        {
            BindWallet();
            SetPanelVisible(true);
            RefreshUI();
        }

        private void HandleShopClosed()
        {
            UnbindWallet();
            SetPanelVisible(false);
        }

        private void BindWallet()
        {
            PlayerWallet wallet = shopManager != null ? shopManager.Context?.Wallet : null;
            if (wallet == _boundWallet) return;

            UnbindWallet();
            _boundWallet = wallet;
            if (_boundWallet != null)
            {
                _boundWallet.OnGoldChanged += HandleGoldChanged;
            }
        }

        private void UnbindWallet()
        {
            if (_boundWallet != null)
            {
                _boundWallet.OnGoldChanged -= HandleGoldChanged;
                _boundWallet = null;
            }
        }

        private void HandleGoldChanged(int _)
        {
            RefreshUI();
        }

        private void SetPanelVisible(bool visible)
        {
            if (_shopPanel != null)
            {
                _shopPanel.SetActive(visible);
            }
        }

        public void RefreshUI()
        {
            if (_shopPanel == null || shopManager == null) return;

            int gold = shopManager.Context?.Wallet != null ? shopManager.Context.Wallet.Gold : 0;
            _goldText.text = $"GOLD: {gold}";

            int rerollCost = shopManager.RerollCost;
            if (_rerollButton != null)
            {
                _rerollButton.gameObject.SetActive(rerollCost >= 0);
                _rerollButton.interactable = gold >= rerollCost;
                _rerollText.text = rerollCost > 0 ? $"REROLL ({rerollCost} G)" : "REROLL (FREE)";
            }

            IReadOnlyList<ShopManager.ShopOffer> offers = shopManager.CurrentOffers;
            for (int i = 0; i < _cards.Count; i++)
            {
                CardWidgets card = _cards[i];
                if (i >= offers.Count || offers[i] == null || offers[i].Item == null)
                {
                    card.Root.SetActive(false);
                    continue;
                }

                card.Root.SetActive(true);
                ShopManager.ShopOffer offer = offers[i];
                ShopItemSO item = offer.Item;

                card.AccentBar.color = item.AccentColor;
                card.CategoryText.text = item.CategoryLabel.ToUpperInvariant();
                card.CategoryText.color = item.AccentColor;
                card.TitleText.text = item.DisplayName;
                card.DescriptionText.text = item.Description;

                bool canBuy = shopManager.CanBuyOffer(i, out int price, out string blockReason);
                card.BuyButton.interactable = canBuy;

                if (canBuy)
                {
                    card.BuyButtonText.text = price > 0 ? $"BUY  ({price} G)" : "TAKE (FREE)";
                    card.BuyButtonImage.color = new Color(0.68f, 0.22f, 0.14f, 1f);
                }
                else
                {
                    card.BuyButtonText.text = offer.IsSold ? "SOLD" : $"{blockReason} ({price} G)";
                    card.BuyButtonImage.color = new Color(0.22f, 0.22f, 0.25f, 0.9f);
                }
            }

            if (_statusText != null)
            {
                _statusText.text = offers.Count == 0 ? "No items available right now." : "Select an item to purchase  |  [ESC] Close";
            }
        }

        private void OnBuyClicked(int slotIndex)
        {
            if (shopManager == null) return;

            if (!shopManager.TryBuyOffer(slotIndex, out string failReason) && _statusText != null)
            {
                _statusText.text = $"Cannot purchase: {failReason}";
            }
        }

        private void OnRerollClicked()
        {
            if (shopManager == null) return;

            if (!shopManager.TryReroll() && _statusText != null)
            {
                _statusText.text = $"Need {shopManager.RerollCost} Gold to reroll.";
            }
        }

        private void OnCloseClicked()
        {
            shopManager?.CloseShop();
        }

        private static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;

            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();
        }

        private void BuildRuntimeUI()
        {
            Canvas canvas = GetComponent<Canvas>();
            if (canvas == null)
            {
                canvas = gameObject.AddComponent<Canvas>();
            }
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 150;

            if (GetComponent<CanvasScaler>() == null)
            {
                CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
            }

            if (GetComponent<GraphicRaycaster>() == null)
            {
                gameObject.AddComponent<GraphicRaycaster>();
            }

            // Fullscreen dimmed backdrop
            _shopPanel = CreateRectObject("ShopOverlay", transform);
            StretchFull(_shopPanel.GetComponent<RectTransform>());
            Image overlayBg = _shopPanel.AddComponent<Image>();
            overlayBg.color = new Color(0.03f, 0.03f, 0.04f, 0.84f);

            // Center window
            GameObject window = CreateRectObject("ShopWindow", _shopPanel.transform);
            RectTransform winRt = window.GetComponent<RectTransform>();
            winRt.anchorMin = new Vector2(0.5f, 0.5f);
            winRt.anchorMax = new Vector2(0.5f, 0.5f);
            winRt.pivot = new Vector2(0.5f, 0.5f);
            winRt.sizeDelta = new Vector2(1280f, 640f);
            Image winBg = window.AddComponent<Image>();
            winBg.color = new Color(0.09f, 0.09f, 0.11f, 0.98f);

            // Header bar
            GameObject header = CreateRectObject("Header", window.transform);
            RectTransform headerRt = header.GetComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(0f, 1f);
            headerRt.anchorMax = new Vector2(1f, 1f);
            headerRt.pivot = new Vector2(0.5f, 1f);
            headerRt.anchoredPosition = Vector2.zero;
            headerRt.sizeDelta = new Vector2(0f, 84f);
            header.AddComponent<Image>().color = new Color(0.13f, 0.11f, 0.12f, 1f);

            Text title = CreateText("Title", header.transform, "COLOSSEUM ARMORY", 30, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(0.95f, 0.88f, 0.72f));
            RectTransform titleRt = title.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0f, 0f);
            titleRt.anchorMax = new Vector2(0.5f, 1f);
            titleRt.offsetMin = new Vector2(32f, 0f);
            titleRt.offsetMax = Vector2.zero;

            _goldText = CreateText("GoldText", header.transform, "GOLD: 0", 26, FontStyle.Bold, TextAnchor.MiddleRight, new Color(1f, 0.82f, 0.25f));
            RectTransform goldRt = _goldText.GetComponent<RectTransform>();
            goldRt.anchorMin = new Vector2(0.5f, 0f);
            goldRt.anchorMax = new Vector2(1f, 1f);
            goldRt.offsetMin = Vector2.zero;
            goldRt.offsetMax = new Vector2(-340f, 0f);

            _rerollButton = CreateButton("RerollButton", header.transform, "REROLL (15 G)", new Color(0.24f, 0.26f, 0.34f), out _rerollText);
            RectTransform rerollRt = _rerollButton.GetComponent<RectTransform>();
            rerollRt.anchorMin = new Vector2(1f, 0.5f);
            rerollRt.anchorMax = new Vector2(1f, 0.5f);
            rerollRt.pivot = new Vector2(1f, 0.5f);
            rerollRt.anchoredPosition = new Vector2(-152f, 0f);
            rerollRt.sizeDelta = new Vector2(170f, 46f);
            _rerollButton.onClick.AddListener(OnRerollClicked);

            Button closeBtn = CreateButton("CloseButton", header.transform, "CLOSE", new Color(0.45f, 0.16f, 0.16f), out _);
            RectTransform closeRt = closeBtn.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 0.5f);
            closeRt.anchorMax = new Vector2(1f, 0.5f);
            closeRt.pivot = new Vector2(1f, 0.5f);
            closeRt.anchoredPosition = new Vector2(-24f, 0f);
            closeRt.sizeDelta = new Vector2(112f, 46f);
            closeBtn.onClick.AddListener(OnCloseClicked);

            // Cards row
            GameObject cardsRow = CreateRectObject("CardsRow", window.transform);
            RectTransform rowRt = cardsRow.GetComponent<RectTransform>();
            rowRt.anchorMin = new Vector2(0f, 0f);
            rowRt.anchorMax = new Vector2(1f, 1f);
            rowRt.offsetMin = new Vector2(28f, 64f);
            rowRt.offsetMax = new Vector2(-28f, -108f);

            HorizontalLayoutGroup layout = cardsRow.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 22f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            _cards.Clear();
            for (int i = 0; i < cardCount; i++)
            {
                _cards.Add(BuildCard(cardsRow.transform, i));
            }

            // Footer status
            _statusText = CreateText("StatusText", window.transform, "Select an item to purchase  |  [ESC] Close", 18, FontStyle.Normal, TextAnchor.MiddleCenter, new Color(0.72f, 0.72f, 0.76f));
            RectTransform statusRt = _statusText.GetComponent<RectTransform>();
            statusRt.anchorMin = new Vector2(0f, 0f);
            statusRt.anchorMax = new Vector2(1f, 0f);
            statusRt.pivot = new Vector2(0.5f, 0f);
            statusRt.anchoredPosition = new Vector2(0f, 14f);
            statusRt.sizeDelta = new Vector2(0f, 36f);
        }

        private CardWidgets BuildCard(Transform parent, int slotIndex)
        {
            GameObject cardObj = CreateRectObject($"OfferCard_{slotIndex + 1}", parent);
            cardObj.AddComponent<Image>().color = new Color(0.14f, 0.14f, 0.17f, 1f);

            // Top accent strip
            GameObject accentObj = CreateRectObject("AccentBar", cardObj.transform);
            RectTransform accentRt = accentObj.GetComponent<RectTransform>();
            accentRt.anchorMin = new Vector2(0f, 1f);
            accentRt.anchorMax = new Vector2(1f, 1f);
            accentRt.pivot = new Vector2(0.5f, 1f);
            accentRt.sizeDelta = new Vector2(0f, 8f);
            Image accentImg = accentObj.AddComponent<Image>();

            Text category = CreateText("Category", cardObj.transform, "WEAPON", 15, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
            RectTransform catRt = category.GetComponent<RectTransform>();
            catRt.anchorMin = new Vector2(0f, 1f);
            catRt.anchorMax = new Vector2(1f, 1f);
            catRt.pivot = new Vector2(0.5f, 1f);
            catRt.anchoredPosition = new Vector2(0f, -20f);
            catRt.sizeDelta = new Vector2(-32f, 26f);

            Text title = CreateText("Title", cardObj.transform, "Item Name", 24, FontStyle.Bold, TextAnchor.UpperLeft, Color.white);
            RectTransform titleRt = title.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -54f);
            titleRt.sizeDelta = new Vector2(-32f, 64f);

            Text desc = CreateText("Description", cardObj.transform, "Description", 17, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.8f, 0.8f, 0.84f));
            RectTransform descRt = desc.GetComponent<RectTransform>();
            descRt.anchorMin = new Vector2(0f, 0f);
            descRt.anchorMax = new Vector2(1f, 1f);
            descRt.offsetMin = new Vector2(16f, 84f);
            descRt.offsetMax = new Vector2(-16f, -124f);

            Button buyBtn = CreateButton("BuyButton", cardObj.transform, "BUY", new Color(0.68f, 0.22f, 0.14f), out Text buyText);
            RectTransform buyRt = buyBtn.GetComponent<RectTransform>();
            buyRt.anchorMin = new Vector2(0f, 0f);
            buyRt.anchorMax = new Vector2(1f, 0f);
            buyRt.pivot = new Vector2(0.5f, 0f);
            buyRt.anchoredPosition = new Vector2(0f, 18f);
            buyRt.sizeDelta = new Vector2(-32f, 52f);

            int capturedIndex = slotIndex;
            buyBtn.onClick.AddListener(() => OnBuyClicked(capturedIndex));

            return new CardWidgets
            {
                Root = cardObj,
                AccentBar = accentImg,
                CategoryText = category,
                TitleText = title,
                DescriptionText = desc,
                BuyButton = buyBtn,
                BuyButtonImage = buyBtn.GetComponent<Image>(),
                BuyButtonText = buyText
            };
        }

        private GameObject CreateRectObject(string objName, Transform parent)
        {
            GameObject go = new GameObject(objName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private Text CreateText(string objName, Transform parent, string content, int fontSize, FontStyle style, TextAnchor align, Color color)
        {
            GameObject go = CreateRectObject(objName, parent);
            Text txt = go.AddComponent<Text>();
            txt.font = _font;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.alignment = align;
            txt.color = color;
            txt.raycastTarget = false;
            return txt;
        }

        private Button CreateButton(string objName, Transform parent, string label, Color bgColor, out Text labelText)
        {
            GameObject go = CreateRectObject(objName, parent);
            Image img = go.AddComponent<Image>();
            img.color = bgColor;

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;

            labelText = CreateText("Label", go.transform, label, 18, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            StretchFull(labelText.GetComponent<RectTransform>());
            return btn;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
