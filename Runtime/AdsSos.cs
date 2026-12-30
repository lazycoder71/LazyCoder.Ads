#if LAZYCODER_ADMOB

using System.Collections.Generic;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using LazyCoder.Inspector;
using LazyCoder.SO;
using UnityEngine;

namespace LazyCoder.Ads
{
    public class AdsSos : ScriptableObjectSingleton<AdsSos>
    {
        [Title("Ad Units")]
        [Tooltip("Editor and development builds only: replaces the units below with Google's test units. Release builds always use the real units.")]
        [SerializeField] private bool _useTestAds = true;

        [SerializeField] private AdsUnitIds _android = new();
        [SerializeField] private AdsUnitIds _ios = new();

        [Title("Config")]
        [SerializeField] private AdPosition _bannerPosition = AdPosition.Bottom;

        [Tooltip("Seconds after the game starts before the first interstitial can show.")]
        [SerializeField, Min(0f)] private float _interstitialStartDelay = 120f;

        [Tooltip("Minimum seconds between the end of any full-screen ad and the next interstitial.")]
        [SerializeField, Min(0f)] private float _interstitialInterval = 30f;

        [Tooltip("Show an app open ad when the player comes back to the game.")]
        [SerializeField] private bool _appOpenOnResume = true;

        [Tooltip("Load retries back off 2, 4, 8… seconds, capped at this.")]
        [SerializeField, Min(1f)] private float _retryDelayMax = 64f;

        [Title("Native")]
        [SerializeField] private AdsNativeTemplate _nativeTemplate = AdsNativeTemplate.Medium;

        [SerializeField] private AdChoicesPlacement _nativeAdChoicesPlacement = AdChoicesPlacement.TopRightCorner;

        [Title("Consent / Testing")]
        [SerializeField] private bool _tagForUnderAgeOfConsent;

        [Tooltip("Editor and development builds only: pretend the device is in this region to test the consent form.")]
        [SerializeField] private DebugGeography _consentDebugGeography = DebugGeography.Disabled;

        [Tooltip("Editor and development builds only: hashed device ids printed by the SDK in logcat / Xcode console; they get test ads and the debug consent geography.")]
        [SerializeField] private List<string> _testDeviceIds = new();

        public static AdPosition BannerPosition => Instance._bannerPosition;

        public static float InterstitialStartDelay => Instance._interstitialStartDelay;

        public static float InterstitialInterval => Instance._interstitialInterval;

        public static bool AppOpenOnResume => Instance._appOpenOnResume;

        public static float RetryDelayMax => Instance._retryDelayMax;

        public static AdsNativeTemplate NativeTemplate => Instance._nativeTemplate;

        public static AdChoicesPlacement NativeAdChoicesPlacement => Instance._nativeAdChoicesPlacement;

        public static bool TagForUnderAgeOfConsent => Instance._tagForUnderAgeOfConsent;

        public static DebugGeography ConsentDebugGeography => Instance._consentDebugGeography;

        // Debug.isDebugBuild is true in the Editor and development builds only, so an asset left on test settings
        // cannot ship test ads or test devices in a release build.
        public static bool UseTestAds => Debug.isDebugBuild && Instance._useTestAds;

        public static List<string> TestDeviceIds => Debug.isDebugBuild ? Instance._testDeviceIds : new List<string>();

        #region Functions -> Public

        public static string GetUnitId(AdsFormat format)
        {
            return GetUnitIds().Get(format);
        }

        #endregion

        #region Functions -> Private

        // A constant instead of #if branches so both serialized fields are always read (no CS0414 on either platform).
#if UNITY_IOS
        private const bool IsIos = true;
#else
        private const bool IsIos = false;
#endif

        private static AdsUnitIds GetUnitIds()
        {
            AdsSos sos = Instance;

            if (UseTestAds)
                return IsIos ? AdsUnitIds.TestIos : AdsUnitIds.TestAndroid;

            return IsIos ? sos._ios : sos._android;
        }

        #endregion
    }
}

#endif
