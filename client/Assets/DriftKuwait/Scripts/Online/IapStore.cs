using System;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityEngine.Purchasing.Extension;

namespace DriftKuwait
{
    /// Real-money purchases through Apple (Unity In-App Purchasing): pearl packs (consumable) and the one-time starter
    /// pack (non-consumable, restorable). Products are created in App Store Connect by tools/asc/iap.py.
    public class IapStore : IDetailedStoreListener
    {
        public const string Pre = "world.embur.arabdrift.";
        public static readonly (string id, int pearls, string fallback)[] Packs =
        {
            (Pre + "pearls_100", 100, "$0.99"),
            (Pre + "pearls_550", 550, "$4.99"),
            (Pre + "pearls_1200", 1200, "$9.99"),
            (Pre + "pearls_2600", 2600, "$19.99"),
            (Pre + "pearls_7000", 7000, "$49.99"),
            (Pre + "pearls_15000", 15000, "$99.99"),
        };
        public const string Starter = Pre + "starter_pack";
        public const string StarterFallback = "$1.99";
        // 1.1: the season pass (consumable: one per season), the monthly pearl card (auto-renewing), the cash doubler
        public const string SeasonPass = Pre + "season_pass";
        public const string SeasonPassFallback = "$6.99";
        public const string Card = Pre + "pearl_card_monthly";
        public const string CardFallback = "$4.99";
        public const string Doubler = Pre + "cash_doubler";
        public const string DoublerFallback = "$3.99";
        public const string ManageSubscriptions = "https://apps.apple.com/account/subscriptions";

        static IapStore inst;
        static IStoreController ctl;
        static IExtensionProvider ext;
        static Action<bool, string> pending;
        static bool restoring;   // a restore gives back the items, never the pearls again

        public static bool Ready => ctl != null;

        public static void Init()
        {
            if (inst != null) return;
            inst = new IapStore();
            try
            {
                var b = ConfigurationBuilder.Instance(StandardPurchasingModule.Instance());
                foreach (var p in Packs) b.AddProduct(p.id, ProductType.Consumable);
                b.AddProduct(Starter, ProductType.NonConsumable);
                b.AddProduct(SeasonPass, ProductType.Consumable);
                b.AddProduct(Doubler, ProductType.NonConsumable);
                b.AddProduct(Card, ProductType.Subscription);
                UnityPurchasing.Initialize(inst, b);
            }
            catch (Exception e) { Debug.LogWarning("[IAP] init failed: " + e.Message); }
        }

        /// The store's local price ("3.990 KD", "$4.99"), or the US price until the store answers.
        public static string Price(string id, string fallback)
        {
            if (ctl == null || Application.isEditor) return fallback;   // the editor's fake store says $0.01
            var p = ctl.products.WithID(id);
            return p != null && p.availableToPurchase && !string.IsNullOrEmpty(p.metadata.localizedPriceString) ? p.metadata.localizedPriceString : fallback;
        }

        /// Starts a purchase; done(true, message) once the pearls / items are in.
        public static void Buy(string id, Action<bool, string> done)
        {
            if (ctl == null) { Init(); done?.Invoke(false, "المتجر مو جاهز .. جرّب بعد شوي"); return; }
            var p = ctl.products.WithID(id);
            if (p == null || !p.availableToPurchase) { done?.Invoke(false, "هالعرض مو متوفر الحين"); return; }
            pending = done;
            ctl.InitiatePurchase(p);
        }

        /// Restores the starter pack on a new phone (Apple requires a restore button for one-time purchases).
        public static void Restore(Action<bool, string> done)
        {
            if (ext == null) { done?.Invoke(false, "المتجر مو جاهز .. جرّب بعد شوي"); return; }
            restoring = true;
            ext.GetExtension<IAppleExtensions>().RestoreTransactions((ok, msg) =>
            {
                restoring = false;
                done?.Invoke(ok, ok ? (Customs.StarterOwned || Perks.Doubler || Perks.CardActive ? "رجّعنا مشترياتك" : "ما في مشتريات نرجّعها") : "ما قدرنا نرجّع المشتريات");
            });
        }

        public void OnInitialized(IStoreController controller, IExtensionProvider extensions)
        {
            ctl = controller; ext = extensions;
            Debug.Log("[IAP] ready, products " + controller.products.all.Length);
            RefreshCard();
        }

        public void OnInitializeFailed(InitializationFailureReason error) => Debug.LogWarning("[IAP] init failed: " + error);
        public void OnInitializeFailed(InitializationFailureReason error, string message) => Debug.LogWarning("[IAP] init failed: " + error + " " + message);

        public PurchaseProcessingResult ProcessPurchase(PurchaseEventArgs e)
        {
            string id = e.purchasedProduct.definition.id;
            string msg = null;
            foreach (var p in Packs)
                if (p.id == id) { Customs.AddPearls(p.pearls); msg = "وصلتك " + UIKit.Num(p.pearls) + " لؤلؤة"; }
            if (id == Starter)
            {
                bool first = !Customs.StarterOwned && !restoring;
                Customs.GrantStarter(first);
                msg = first ? "عرض البداية صار لك!" : "رجّعنا عرض البداية";
            }
            if (id == SeasonPass) { Season.GrantPass(); msg = "صار عندك جواز الموسم!"; }
            if (id == Doubler) { bool had = Perks.Doubler; Perks.Doubler = true; msg = had ? "رجّعنا مضاعف الكاش" : "الكاش صار دبل!"; }
            if (id == Card)
            {
                bool fresh = !restoring;
                RefreshCard(e.purchasedProduct);
                if (!Perks.CardActive) Perks.CardUntil = DateTime.UtcNow.AddDays(30);   // receipt not readable yet: a month from now
                if (fresh) Customs.AddPearls(Perks.CardNow);
                msg = fresh ? "بطاقة اللؤلؤ شغّالة .. وصلتك " + UIKit.Num(Perks.CardNow) + " لؤلؤة" : "رجّعنا بطاقة اللؤلؤ";
            }
            Debug.Log("[IAP] granted " + id);
            var cb = pending; pending = null;
            cb?.Invoke(msg != null, msg ?? "");
            return PurchaseProcessingResult.Complete;
        }

        /// Reads the pearl card's paid-until date from Apple's receipt.
        static void RefreshCard(Product p = null)
        {
            try
            {
                if (p == null && ctl != null) p = ctl.products.WithID(Card);
                if (p == null || !p.hasReceipt || string.IsNullOrEmpty(p.receipt)) return;
                var info = new SubscriptionManager(p, null).getSubscriptionInfo();
                if (info == null) return;
                var until = info.getExpireDate();
                if (until > DateTime.MinValue) Perks.CardUntil = DateTime.SpecifyKind(until, DateTimeKind.Utc);
            }
            catch (Exception ex) { Debug.Log("[IAP] card receipt: " + ex.Message); }
        }

        public void OnPurchaseFailed(Product product, PurchaseFailureReason reason) => Fail(reason.ToString());
        public void OnPurchaseFailed(Product product, PurchaseFailureDescription d) => Fail(d.reason.ToString());

        static void Fail(string why)
        {
            Debug.Log("[IAP] purchase failed: " + why);
            var cb = pending; pending = null;
            cb?.Invoke(false, why == "UserCancelled" ? "" : "ما تمت العملية .. ما انخصم شي");
        }
    }
}
