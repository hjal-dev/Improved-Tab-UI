using System.Collections.Generic;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.Trading;
using EFT.UI;
using HarmonyLib;
using ImprovedTabUI.Config;
using ImprovedTabUI.UI;
using UnityEngine;

namespace ImprovedTabUI.Eft
{
    internal static class ScreenKeys
    {
        private const float TraderWait = 3f;
        private const int TraderCheckInterval = 120;

        private static readonly AccessTools.FieldRef<MerchantsList, List<Trader>> MerchantTraders =
            AccessTools.FieldRefAccess<MerchantsList, List<Trader>>("_tradersList");

        private static readonly AccessTools.FieldRef<TraderScreensGroup, TraderScreensGroup.TraderScreenController> TraderController =
            AccessTools.FieldRefAccess<TraderScreensGroup, TraderScreensGroup.TraderScreenController>("_traderScreenController");

        private static readonly HashSet<string> VanillaTraders = new HashSet<string>
        {
            "54cb50c76803fa8b248b4571",
            "54cb57776803fa99248b456e",
            "579dc571d53a0658a154fbec",
            "58330581ace78e27b8b10cee",
            "5935c25fb3acc3127c3d8cd9",
            "5a7c2eca46aef81a7ca2145d",
            "5ac3b934156ae10c4430e83c",
            "5c0647fdd443bc2504c2d371",
            "638f541a29ffd1183d187f57",
            "656f0f98d80a697f855d34b1",
            "6617beeaa9cfa777ca915b7c",
            "6864e812f9fe664cb8b8e152"
        };

        private static readonly List<ScreenKey> Keys = new List<ScreenKey>();
        private static readonly HashSet<string> KnownTraders = new HashSet<string>();

        private static string _pendingTrader;
        private static float _pendingUntil;

        internal sealed class ScreenKey
        {
            internal EMenuType Menu;
            internal int NameText;
            internal string TraderId;
            internal Trader Trader;
            internal ConfigEntry<KeyboardShortcut> Key;

            internal bool IsModded
            {
                get { return TraderId != null && !VanillaTraders.Contains(TraderId); }
            }

            internal string Name
            {
                get { return Trader != null ? Trader.LocalizedName : UiText.Get(NameText); }
            }
        }

        internal static IReadOnlyList<ScreenKey> All
        {
            get
            {
                AddScreens();
                AddTraders();

                foreach (ScreenKey key in Keys)
                {
                    if (key.Trader != null)
                    {
                        TabSettings.SetScreenName(key.Key, key.Name);
                    }
                }

                return Keys;
            }
        }

        internal static void Update()
        {
            AddScreens();

            if (Time.frameCount % TraderCheckInterval == 0)
            {
                AddTraders();
            }

            OpenPendingTrader();

            if (InventoryOpener.InRaid || UiInput.IsTyping())
            {
                return;
            }

            ScreenKey best = null;
            int bestModifiers = -1;

            foreach (ScreenKey key in Keys)
            {
                int modifiers = key.Key.Value.MainKey != KeyCode.None ? UiInput.PressedNow(key.Key.Value) : -1;

                if (modifiers > bestModifiers)
                {
                    best = key;
                    bestModifiers = modifiers;
                }
            }

            if (best != null)
            {
                Open(best);
            }
        }

        internal static void ClearKeys()
        {
            foreach (ScreenKey key in Keys)
            {
                if (key.Key.Value.MainKey != KeyCode.None)
                {
                    key.Key.Value = KeyboardShortcut.Empty;
                }
            }
        }

        internal static void AddScreens()
        {
            if (Keys.Count > 0)
            {
                return;
            }

            AddScreen(EMenuType.Trade, UiText.Traders, "Traders");
            AddScreen(EMenuType.RagFair, UiText.FleaMarket, "Flea Market");
            AddScreen(EMenuType.Hideout, UiText.Hideout, "Hideout");
            AddScreen(EMenuType.Handbook, UiText.Handbook, "Handbook");
            AddScreen(EMenuType.Chat, UiText.Messenger, "Messenger");
        }

        private static void AddScreen(EMenuType menu, int nameText, string id)
        {
            Keys.Add(new ScreenKey { Menu = menu, NameText = nameText, Key = TabSettings.ScreenKey(id, id, 100 - Keys.Count) });
        }

        private static void AddTraders()
        {
            foreach (Trader trader in Traders())
            {
                if (!Listed(trader) || !KnownTraders.Add(trader.Id))
                {
                    continue;
                }

                Keys.Add(new ScreenKey
                {
                    Menu = EMenuType.Trade,
                    TraderId = trader.Id,
                    Trader = trader,
                    Key = TabSettings.ScreenKey("Trader " + trader.Id, trader.LocalizedName, 50 - KnownTraders.Count)
                });
            }
        }

        private static bool Listed(Trader trader)
        {
            return trader != null && trader.Info != null && trader.Info.Available && trader.Settings != null && !trader.Settings.AvailableInRaid;
        }

        private static IEnumerable<Trader> Traders()
        {
            if (!Singleton<ClientApplication<IEftSession>>.Instantiated)
            {
                return new Trader[0];
            }

            IEftSession session = Singleton<ClientApplication<IEftSession>>.Instance.GetClientBackEndSession();
            return session != null && session.Traders != null ? session.Traders : new Trader[0];
        }

        private static void Open(ScreenKey key)
        {
            if (key.TraderId == null)
            {
                Click(key.Menu);
                return;
            }

            TraderScreensGroup group = MonoBehaviourSingleton<MenuUI>.Instantiated ? MonoBehaviourSingleton<MenuUI>.Instance.TraderScreensGroup : null;

            if (group != null && group.isActiveAndEnabled && TraderController(group) != null)
            {
                Trader trader = Find(group.TradersList, key.TraderId);

                if (trader != null && trader != group.Trader)
                {
                    group.SelectTrader(trader);
                }

                return;
            }

            if (ShowInList(key.TraderId))
            {
                return;
            }

            if (Click(EMenuType.Trade))
            {
                _pendingTrader = key.TraderId;
                _pendingUntil = Time.unscaledTime + TraderWait;
            }
        }

        private static void OpenPendingTrader()
        {
            if (_pendingTrader == null)
            {
                return;
            }

            if (Time.unscaledTime > _pendingUntil || ShowInList(_pendingTrader))
            {
                _pendingTrader = null;
            }
        }

        private static bool ShowInList(string traderId)
        {
            MerchantsList list = MonoBehaviourSingleton<MenuUI>.Instantiated && MonoBehaviourSingleton<MenuUI>.Instance.TradingScreen != null
                ? MonoBehaviourSingleton<MenuUI>.Instance.TradingScreen._merchantsList
                : null;

            List<Trader> traders = list != null && list.isActiveAndEnabled ? MerchantTraders(list) : null;

            if (traders == null)
            {
                return false;
            }

            Trader trader = Find(traders, traderId);

            if (trader != null)
            {
                list.ShowTrader(trader);
            }

            return true;
        }

        private static Trader Find(IEnumerable<Trader> traders, string id)
        {
            if (traders == null)
            {
                return null;
            }

            foreach (Trader trader in traders)
            {
                if (Listed(trader) && trader.Id == id)
                {
                    return trader;
                }
            }

            return null;
        }

        private static bool Click(EMenuType menu)
        {
            MenuTaskBar bar = MonoBehaviourSingleton<PreloaderUI>.Instantiated ? MonoBehaviourSingleton<PreloaderUI>.Instance.MenuTaskBar : null;

            if (bar == null || !bar.isActiveAndEnabled || bar._toggleButtons == null || !bar._toggleButtons.TryGetValue(menu, out AnimatedToggle toggle))
            {
                return false;
            }

            if (toggle == null || !toggle.IsActive() || !toggle.IsInteractable() || (bar.CanvasGroup != null && !bar.CanvasGroup.blocksRaycasts))
            {
                return false;
            }

            if (!toggle.isOn)
            {
                toggle.isOn = true;
            }

            return true;
        }
    }
}
