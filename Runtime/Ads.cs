#if LAZYCODER_ADMOB

using System;
using System.Collections.Generic;
using System.Diagnostics;
using Cysharp.Threading.Tasks;
using GoogleMobileAds.Api;
using GoogleMobileAds.Common;
using GoogleMobileAds.Ump.Api;
using LazyCoder.Core;
using UnityEngine;

namespace LazyCoder.Ads
{
    /// <summary>
    /// AdMob (Google Mobile Ads) front door: consent, SDK init, banner, native, interstitial, rewarded and app open ads.
    /// Every format preloads itself after init and reloads after each show, so callers only ask and show.
    /// </summary>
    public static class Ads
    {
        private const string LogHeader = "Ads";

        private static AdsBanner s_banner = new();
        private static AdsInterstitial s_interstitial = new();
        private static AdsRewarded s_rewarded = new();
        private static AdsAppOpen s_appOpen = new();
        private static AdsNative s_native = new();

        private static UniTask? s_initTask;
        private static UniTask? s_sdkInitTask;

        private static bool s_isBannerWanted;
        private static bool s_isNoAds;
        private static bool s_isAppOpenSkipped;
        private static float s_lastFullScreenTime = float.NegativeInfinity;
        private static float s_startTime;

        /// <summary>
        /// True while a full-screen ad covers the game: pause gameplay and audio on it.
        /// </summary>
        public static event Action<bool> EventFullScreenChanged;

        /// <summary>
        /// Every paid impression, for revenue analytics.
        /// </summary>
        public static event Action<AdsRevenue> EventPaid;

        /// <summary>
        /// The banner appeared, disappeared or changed height: re-layout UI that sits next to it.
        /// </summary>
        public static event Action EventBannerChanged;

        /// <summary>
        /// The native ad appeared or disappeared: re-layout UI around it.
        /// </summary>
        public static event Action EventNativeChanged;

        public static bool IsInitialized { get; private set; }

        public static bool IsShowingFullScreen { get; private set; }

        /// <summary>
        /// Removes banner, native, interstitial and app open ads (rewarded ads stay, the player asks for those).
        /// Not saved here: set it again at startup from the game's own purchase data.
        /// </summary>
        public static bool IsNoAds
        {
            get => s_isNoAds;
            set
            {
                if (s_isNoAds == value)
                    return;

                s_isNoAds = value;

                if (value)
                {
                    s_banner.Destroy();
                    s_native.Hide();
                }
                else if (s_isBannerWanted && IsInitialized)
                {
                    s_banner.Show();
                }
            }
        }

        public static bool IsBannerShowing => s_banner.IsShowing;

        public static float BannerHeightInPixels => s_banner.HeightInPixels;

        public static bool IsNativeReady => !s_isNoAds && s_native.IsReady;

        public static bool IsNativeShowing => s_native.IsShowing;

        public static Vector2 NativeSizeInPixels => s_native.SizeInPixels;

        public static bool IsInterstitialReady => !s_isNoAds && !IsInterstitialCoolingDown && s_interstitial.IsReady;

        public static bool IsRewardedReady => s_rewarded.IsReady;

        public static bool IsAppOpenReady => !s_isNoAds && s_appOpen.IsReady;

        /// <summary>
        /// The player is in a region that requires a privacy options entry point (e.g. a button in Settings).
        /// </summary>
        public static bool IsPrivacyOptionsRequired =>
            ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;

        private static bool IsInterstitialCoolingDown =>
            Time.realtimeSinceStartup - s_startTime < AdsSos.InterstitialStartDelay ||
            Time.realtimeSinceStartup - s_lastFullScreenTime < AdsSos.InterstitialInterval;

        #region Functions -> Public

        /// <summary>
        /// Gathers consent (shows the UMP form when required), then initializes the SDK and preloads every format.
        /// Safe to call more than once; later calls await the first.
        /// </summary>
        public static UniTask InitAsync()
        {
            s_initTask ??= InitInternalAsync().Preserve();

            return s_initTask.Value;
        }

        public static void ShowBanner()
        {
            s_isBannerWanted = true;

            if (IsInitialized && !s_isNoAds)
                s_banner.Show();
        }

        public static void HideBanner()
        {
            s_isBannerWanted = false;
            s_banner.Hide();
        }

        /// <summary>
        /// Shows the native ad at its template's natural size, pinned to <paramref name="position"/>.
        /// Called again while showing, it only moves the ad.
        /// </summary>
        /// <returns>False when not loaded yet or removed by <see cref="IsNoAds"/>.</returns>
        public static bool ShowNative(AdPosition position)
        {
            return !s_isNoAds && IsInitialized && s_native.Show(position);
        }

        /// <summary>
        /// Shows the native ad fitted to the screen area of <paramref name="target"/> (e.g. an empty slot in a popup),
        /// measured once now: it does not follow the target afterwards. Called again while showing, it only moves the ad.
        /// </summary>
        /// <returns>False when not loaded yet, removed by <see cref="IsNoAds"/> or the target has no area.</returns>
        public static bool ShowNative(RectTransform target)
        {
            return !s_isNoAds && IsInitialized && s_native.Show(target);
        }

        /// <summary>
        /// Hides the native ad and loads a fresh one for the next show.
        /// </summary>
        public static void HideNative()
        {
            s_native.Hide();
        }

        /// <returns>True if the ad was shown; false when not ready, still in the start delay, cooling down or removed by <see cref="IsNoAds"/>.</returns>
        public static UniTask<bool> ShowInterstitialAsync()
        {
            if (s_isNoAds || IsInterstitialCoolingDown)
                return UniTask.FromResult(false);

            return ShowFullScreenAsync(s_interstitial);
        }

        /// <returns>True only if the player watched long enough to earn the reward.</returns>
        public static UniTask<bool> ShowRewardedAsync()
        {
            return ShowFullScreenAsync(s_rewarded);
        }

        /// <summary>
        /// Shows the app open ad now, e.g. once the loading screen ends on a cold start.
        /// Resuming the app shows it by itself when <see cref="AdsSos.AppOpenOnResume"/> is on.
        /// </summary>
        public static UniTask<bool> ShowAppOpenAsync()
        {
            if (s_isNoAds)
                return UniTask.FromResult(false);

            return ShowFullScreenAsync(s_appOpen);
        }

        /// <summary>
        /// Call before sending the player out of the app on purpose (store purchase, share sheet, rating page)
        /// so coming back does not greet them with an app open ad.
        /// </summary>
        public static void SkipNextAppOpen()
        {
            s_isAppOpenSkipped = true;
        }

        public static async UniTask ShowPrivacyOptionsAsync()
        {
            var formSource = new UniTaskCompletionSource<FormError>();
            ConsentForm.ShowPrivacyOptionsForm(error => formSource.TrySetResult(error));

            FormError formError = await formSource.Task;
            await UniTask.SwitchToMainThread();

            if (formError != null)
                LogWarning($"Privacy options form: {formError.Message}");

            // Consent given only now (it was refused or unavailable at startup) is the first chance to start the SDK.
            if (!IsInitialized && ConsentInformation.CanRequestAds())
                await InitSdkAsync();
        }

        #endregion

        #region Functions -> Internal

        /// <summary>
        /// The SDK raises ad events on its own threads, where Unity APIs throw; every ad callback goes through here.
        /// </summary>
        internal static void RunOnMainThread(Action action)
        {
            MobileAdsEventExecutor.ExecuteInUpdate(action);
        }

        internal static void RaisePaid(AdsRevenue revenue)
        {
            EventPaid?.Invoke(revenue);
        }

        internal static float GetRetryDelay(int attempt)
        {
            return Mathf.Min(Mathf.Pow(2f, attempt + 1), AdsSos.RetryDelayMax);
        }

        internal static string GetAdSourceName(Func<ResponseInfo> getResponseInfo)
        {
            // The response info can be gone if the ad was already destroyed; the source name is a nice-to-have.
            try
            {
                return getResponseInfo()?.GetLoadedAdapterResponseInfo()?.AdSourceName;
            }
            catch (Exception)
            {
                return null;
            }
        }

        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
        internal static void Log(string message)
        {
            LzDebug.Log(LogHeader, message);
        }

        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
        internal static void LogWarning(string message)
        {
            LzDebug.LogWarning(LogHeader, message);
        }

        #endregion

        #region Functions -> Private

        // Statics survive entering Play mode when domain reload is off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            AppStateEventNotifier.AppStateChanged -= AppStateEventNotifier_AppStateChanged;

            s_banner = new AdsBanner();
            s_interstitial = new AdsInterstitial();
            s_rewarded = new AdsRewarded();
            s_appOpen = new AdsAppOpen();
            s_native = new AdsNative();

            s_initTask = null;
            s_sdkInitTask = null;

            s_isBannerWanted = false;
            s_isNoAds = false;
            s_isAppOpenSkipped = false;
            s_lastFullScreenTime = float.NegativeInfinity;
            s_startTime = Time.realtimeSinceStartup;

            IsInitialized = false;
            IsShowingFullScreen = false;

            EventFullScreenChanged = null;
            EventPaid = null;
            EventBannerChanged = null;
            EventNativeChanged = null;
        }

        private static async UniTask InitInternalAsync()
        {
            MobileAds.SetRequestConfiguration(new RequestConfiguration
            {
                TestDeviceIds = new List<string>(AdsSos.TestDeviceIds),
            });

            await GatherConsentAsync();

            // Consent from an earlier session still counts when this session's update failed (e.g. offline).
            if (!ConsentInformation.CanRequestAds())
            {
                LogWarning("Consent does not allow requesting ads yet");
                return;
            }

            await InitSdkAsync();
        }

        private static async UniTask GatherConsentAsync()
        {
            var request = new ConsentRequestParameters
            {
                TagForUnderAgeOfConsent = AdsSos.TagForUnderAgeOfConsent,
            };

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            request.ConsentDebugSettings = new ConsentDebugSettings
            {
                DebugGeography = AdsSos.ConsentDebugGeography,
                TestDeviceHashedIds = new List<string>(AdsSos.TestDeviceIds),
            };
#endif

            var updateSource = new UniTaskCompletionSource<FormError>();
            ConsentInformation.Update(request, error => updateSource.TrySetResult(error));

            FormError updateError = await updateSource.Task;
            await UniTask.SwitchToMainThread();

            if (updateError != null)
            {
                LogWarning($"Consent info update failed: {updateError.Message}");
                return;
            }

            var formSource = new UniTaskCompletionSource<FormError>();
            ConsentForm.LoadAndShowConsentFormIfRequired(error => formSource.TrySetResult(error));

            FormError formError = await formSource.Task;
            await UniTask.SwitchToMainThread();

            if (formError != null)
                LogWarning($"Consent form: {formError.Message}");
        }

        private static UniTask InitSdkAsync()
        {
            s_sdkInitTask ??= InitSdkInternalAsync().Preserve();

            return s_sdkInitTask.Value;
        }

        private static async UniTask InitSdkInternalAsync()
        {
            var initSource = new UniTaskCompletionSource();
            MobileAds.Initialize(_ => initSource.TrySetResult());

            await initSource.Task;
            await UniTask.SwitchToMainThread();

            IsInitialized = true;
            Log("Initialized");

            s_banner.EventChanged += Banner_EventChanged;
            s_native.EventChanged += Native_EventChanged;
            AppStateEventNotifier.AppStateChanged += AppStateEventNotifier_AppStateChanged;

            s_interstitial.Request();
            s_rewarded.Request();
            s_appOpen.Request();
            s_native.Request();

            if (s_isBannerWanted && !s_isNoAds)
                s_banner.Show();
        }

        private static async UniTask<bool> ShowFullScreenAsync<TAd>(AdsFullScreen<TAd> ad) where TAd : class
        {
            if (!IsInitialized || IsShowingFullScreen)
                return false;

            if (!ad.IsReady)
            {
                ad.Request();
                return false;
            }

            SetShowingFullScreen(true);

            try
            {
                return await ad.ShowAsync();
            }
            finally
            {
                s_lastFullScreenTime = Time.realtimeSinceStartup;
                SetShowingFullScreen(false);
            }
        }

        private static void SetShowingFullScreen(bool isShowing)
        {
            IsShowingFullScreen = isShowing;
            EventFullScreenChanged?.Invoke(isShowing);
        }

        private static async UniTaskVoid ShowAppOpenOnResumeAsync()
        {
            await UniTask.SwitchToMainThread();

            if (s_isAppOpenSkipped)
            {
                s_isAppOpenSkipped = false;
                return;
            }

            // Coming back from a full-screen ad's click-through also counts as a resume.
            if (!AdsSos.AppOpenOnResume || IsShowingFullScreen)
                return;

            await ShowAppOpenAsync();
        }

        #endregion

        #region Functions -> Event Handlers

        private static void AppStateEventNotifier_AppStateChanged(AppState state)
        {
            if (state == AppState.Foreground)
                ShowAppOpenOnResumeAsync().Forget();
        }

        private static void Banner_EventChanged()
        {
            EventBannerChanged?.Invoke();
        }

        private static void Native_EventChanged()
        {
            EventNativeChanged?.Invoke();
        }

        #endregion
    }
}

#endif
