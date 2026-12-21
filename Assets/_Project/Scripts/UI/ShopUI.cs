using System;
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
    /// Binds directly to Hierarchy UI objects when assigned, or auto-builds at runtime if empty.
    /// </summary>
    public class ShopUI : MonoBehaviour
    {
        [Serializable]
        public sealed class CardWidgets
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

        [Header("Hierarchy UI References (Auto-built if empty)")]
        [SerializeField] private GameObject shopPanel;
        [SerializeField] private Text goldText;
        [SerializeField] private Text statusText;
        [SerializeField] private Button rerollButton;
        [SerializeField] private Text rerollText;
        [SerializeField] private Button closeButton;
        [SerializeField] private List<CardWidgets> cards = new();

        [Header("Fallback Layout")]
        [SerializeField] private int cardCount = 4;

        private Font _font;
        private PlayerWallet _boundWallet;

        private void Awake()
        {
            if (shopManager == null)
            {
                shopManager = FindAnyObjectByType<ShopManager>();
            }

            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EnsureEventSystem();

            if (shopPanel == null)
            {
                BuildRuntimeUI();
            }
            else
            {
                BindHierarchyButtons();
            }

            SetPanelVisible(false);
        }

        private void BindHierarchyButtons()
        {
            if (rerollButton != null)
            {
                rerollButton.onClick.RemoveListener(OnRerollClicked);
                rerollButton.onClick.AddListener(OnRerollClicked);
            }

            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(OnCloseClicked);
                closeButton.onClick.AddListener(OnCloseClicked);
            }

            for (int i = 0; i < cards.Count; i++)
            {
                CardWidgets card = cards[i];
                if (card?.BuyButton == null) continue;
                int captured = i;
                card.BuyButton.onClick.RemoveAllListeners();
                card.BuyButton.onClick.AddListener(() => OnBuyClicked(captured));
            }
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

        private void HandleGoldChanged(int _) => RefreshUI();

        private void SetPanelVisible(bool visible)
        {
            if (shopPanel != null) shopPanel.SetActive(visible);
        }

        public void RefreshUI()
        {
            if (shopPanel == null || shopManager == null) return;

            int gold = shopManager.Context?.Wallet != null ? shopManager.Context.Wallet.Gold : 0;
            if (goldText != null) goldText.text = $"{gold} G";

            int rerollCost = shopManager.RerollCost;
            if (rerollButton != null)
            {
                rerollButton.gameObject.SetActive(rerollCost >= 0);
                rerollButton.interactable = gold >= rerollCost;
                if (rerollText != null)
                {
                    rerollText.text = rerollCost > 0 ? $"REROLL ({rerollCost} G)" : "REROLL (FREE)";
                }
            }

            IReadOnlyList<ShopManager.ShopOffer> offers = shopManager.CurrentOffers;
            for (int i = 0; i < cards.Count; i++)
            {
                CardWidgets card = cards[i];
                if (card?.Root == null) continue;

                if (i >= offers.Count || offers[i] == null || offers[i].Item == null)
                {
                    card.Root.SetActive(false);
                    continue;
                }

                card.Root.SetActive(true);
                ShopManager.ShopOffer offer = offers[i];
                ShopItemSO item = offer.Item;

                if (card.AccentBar != null) card.AccentBar.color = item.AccentColor;
                if (card.CategoryText != null)
                {
                    card.CategoryText.text = item.CategoryLabel.ToUpperInvariant();
                    card.CategoryText.color = item.AccentColor;
                }
                if (card.TitleText != null) card.TitleText.text = item.DisplayName;
                if (card.DescriptionText != null) card.DescriptionText.text = item.Description;

                bool canBuy = shopManager.CanBuyOffer(i, out int price, out string blockReason);
                if (card.BuyButton != null) card.BuyButton.interactable = canBuy;

                if (canBuy)
                {
                    if (card.BuyButtonText != null) card.BuyButtonText.text = price > 0 ? $"BUY  ({price} G)" : "TAKE (FREE)";
                    if (card.BuyButtonImage != null) card.BuyButtonImage.color = new Color(0.68f, 0.22f, 0.14f, 1f);
                }
                else
                {
                    if (card.BuyButtonText != null) card.BuyButtonText.text = offer.IsSold ? "SOLD" : $"{blockReason} ({price} G)";
                    if (card.BuyButtonImage != null) card.BuyButtonImage.color = new Color(0.22f, 0.22f, 0.25f, 0.9f);
                }
            }

            if (statusText != null)
            {
                statusText.text = offers.Count == 0
                    ? "No items available right now."
                    : "Select an item to purchase  |  [ESC] Close";
            }
        }

        private void OnBuyClicked(int slotIndex)
        {
            if (shopManager == null) return;
            if (!shopManager.TryBuyOffer(slotIndex, out string failReason) && statusText != null)
            {
                statusText.text = $"Cannot purchase: {failReason}";
            }
        }

        private void OnRerollClicked()
        {
            if (shopManager == null) return;
            if (!shopManager.TryReroll() && statusText != null)
            {
                statusText.text = $"Need {shopManager.RerollCost} Gold to reroll.";
            }
        }

        private void OnCloseClicked() => shopManager?.CloseShop();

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
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 150;

            if (GetComponent<CanvasScaler>() == null)
            {
                CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
            }

            if (GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();

            shopPanel = CreateRectObject("ShopOverlay", transform);
            StretchFull(shopPanel.GetComponent<RectTransform>());
            shopPanel.AddComponent<Image>().color = new Color(0.03f, 0.03f, 0.04f, 0.84f);

            GameObject window = CreateRectObject("ShopWindow", shopPanel.transform);
            RectTransform winRt = window.GetComponent<RectTransform>();
            winRt.anchorMin = new Vector2(0.5f, 0.5f);
            winRt.anchorMax = new Vector2(0.5f, 0.5f);
            winRt.sizeDelta = new Vector2(1280f, 640f);
            window.AddComponent<Image>().color = new Color(0.09f, 0.09f, 0.11f, 0.98f);

            GameObject header = CreateRectObject("Header", window.transform);
            RectTransform headerRt = header.GetComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(0f, 1f);
            headerRt.anchorMax = new Vector2(1f, 1f);
            headerRt.pivot = new Vector2(0.5f, 1f);
            headerRt.sizeDelta = new Vector2(0f, 84f);
            header.AddComponent<Image>().color = new Color(0.13f, 0.11f, 0.12f, 1f);

            Text title = CreateText("Title", header.transform, "COLOSSEUM ARMORY", 30, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(0.95f, 0.88f, 0.72f));
            RectTransform titleRt = title.GetComponent<RectTransform>();
            titleRt.anchorMin = Vector2.zero;
            titleRt.anchorMax = new Vector2(0.5f, 1f);
            titleRt.offsetMin = new Vector2(32f, 0f);
            titleRt.offsetMax = Vector2.zero;

            goldText = CreateText("GoldText", header.transform, "0 G", 26, FontStyle.Bold, TextAnchor.MiddleRight, new Color(1f, 0.82f, 0.25f));
            RectTransform goldRt = goldText.GetComponent<RectTransform>();
            goldRt.anchorMin = new Vector2(0.5f, 0f);
            goldRt.anchorMax = Vector2.one;
            goldRt.offsetMin = Vector2.zero;
            goldRt.offsetMax = new Vector2(-340f, 0f);

            rerollButton = CreateButton("RerollButton", header.transform, "REROLL (15 G)", new Color(0.24f, 0.26f, 0.34f), out rerollText);
            RectTransform rerollRt = rerollButton.GetComponent<RectTransform>();
            rerollRt.anchorMin = new Vector2(1f, 0.5f);
            rerollRt.anchorMax = new Vector2(1f, 0.5f);
            rerollRt.pivot = new Vector2(1f, 0.5f);
            rerollRt.anchoredPosition = new Vector2(-152f, 0f);
            rerollRt.sizeDelta = new Vector2(170f, 46f);
            rerollButton.onClick.AddListener(OnRerollClicked);

            closeButton = CreateButton("CloseButton", header.transform, "CLOSE", new Color(0.45f, 0.16f, 0.16f), out _);
            RectTransform closeRt = closeButton.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 0.5f);
            closeRt.anchorMax = new Vector2(1f, 0.5f);
            closeRt.pivot = new Vector2(1f, 0.5f);
            closeRt.anchoredPosition = new Vector2(-24f, 0f);
            closeRt.sizeDelta = new Vector2(112f, 46f);
            closeButton.onClick.AddListener(OnCloseClicked);

            GameObject cardsRow = CreateRectObject("CardsRow", window.transform);
            RectTransform rowRt = cardsRow.GetComponent<RectTransform>();
            rowRt.anchorMin = Vector2.zero;
            rowRt.anchorMax = Vector2.one;
            rowRt.offsetMin = new Vector2(28f, 64f);
            rowRt.offsetMax = new Vector2(-28f, -108f);

            HorizontalLayoutGroup layout = cardsRow.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 22f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            cards.Clear();
            for (int i = 0; i < cardCount; i++)
            {
                cards.Add(BuildCard(cardsRow.transform, i));
            }

            statusText = CreateText("StatusText", window.transform, "Select an item to purchase  |  [ESC] Close", 18, FontStyle.Normal, TextAnchor.MiddleCenter, new Color(0.72f, 0.72f, 0.76f));
            RectTransform statusRt = statusText.GetComponent<RectTransform>();
            statusRt.anchorMin = Vector2.zero;
            statusRt.anchorMax = new Vector2(1f, 0f);
            statusRt.pivot = new Vector2(0.5f, 0f);
            statusRt.anchoredPosition = new Vector2(0f, 14f);
            statusRt.sizeDelta = new Vector2(0f, 36f);
        }

        private CardWidgets BuildCard(Transform parent, int slotIndex)
        {
            GameObject cardObj = CreateRectObject($"OfferCard_{slotIndex + 1}", parent);
            cardObj.AddComponent<Image>().color = new Color(0.14f, 0.14f, 0.17f, 1f);

            GameObject accentObj = CreateRectObject("AccentBar", cardObj.transform);
            RectTransform accentRt = accentObj.GetComponent<RectTransform>();
            accentRt.anchorMin = new Vector2(0f, 1f);
            accentRt.anchorMax = Vector2.one;
            accentRt.pivot = new Vector2(0.5f, 1f);
            accentRt.sizeDelta = new Vector2(0f, 8f);
            Image accentImg = accentObj.AddComponent<Image>();

            Text category = CreateText("Category", cardObj.transform, "WEAPON", 15, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
            RectTransform catRt = category.GetComponent<RectTransform>();
            catRt.anchorMin = new Vector2(0f, 1f);
            catRt.anchorMax = Vector2.one;
            catRt.pivot = new Vector2(0.5f, 1f);
            catRt.anchoredPosition = new Vector2(0f, -20f);
            catRt.sizeDelta = new Vector2(-32f, 26f);

            Text title = CreateText("Title", cardObj.transform, "Item Name", 24, FontStyle.Bold, TextAnchor.UpperLeft, Color.white);
            RectTransform titleRt = title.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = Vector2.one;
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -54f);
            titleRt.sizeDelta = new Vector2(-32f, 64f);

            Text desc = CreateText("Description", cardObj.transform, "Description", 17, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.8f, 0.8f, 0.84f));
            RectTransform descRt = desc.GetComponent<RectTransform>();
            descRt.anchorMin = Vector2.zero;
            descRt.anchorMax = Vector2.one;
            descRt.offsetMin = new Vector2(16f, 84f);
            descRt.offsetMax = new Vector2(-16f, -124f);

            Button buyBtn = CreateButton("BuyButton", cardObj.transform, "BUY", new Color(0.68f, 0.22f, 0.14f), out Text buyText);
            RectTransform buyRt = buyBtn.GetComponent<RectTransform>();
            buyRt.anchorMin = Vector2.zero;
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

        private static GameObject CreateRectObject(string objName, Transform parent)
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
