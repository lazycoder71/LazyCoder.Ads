#if LAZYCODER_ADMOB

using System;
using Cysharp.Threading.Tasks;
using GoogleMobileAds.Api;
using UnityEngine;
#if UNITY_EDITOR
// The SDK's editor client draws nothing for a native overlay: the editor shows a look-alike instead.
using NativeAd = LazyCoder.Ads.AdsNativePlaceholder;
#else
using NativeAd = GoogleMobileAds.Api.NativeOverlayAd;
#endif

namespace LazyCoder.Ads
{
    /// <summary>
    /// One native overlay ad drawn by the SDK with Google's templates, on top of the game.
    /// Preloaded like the full-screen formats; each hide throws the ad away and loads a fresh one,
    /// so every show is a new impression. In the editor nothing is loaded: <see cref="AdsNativePlaceholder"/> stands in.
    /// </summary>
    internal sealed class AdsNative
    {
        // Google: a native ad should be shown within an hour of loading.
        private const float ExpireSeconds = 3600f;

        private NativeAd _ad;
        private string _adUnitId;
        private float _loadedTime;
        private bool _isLoading;
        private bool _isShowing;
        private int _retryAttempt;

        public event Action EventChanged;

        public bool IsReady => _ad != null && !_isShowing && !IsExpired;

        public bool IsShowing => _isShowing;

        public Vector2 SizeInPixels =>
            _isShowing ? new Vector2(_ad.GetTemplateWidthInPixels(), _ad.GetTemplateHeightInPixels()) : Vector2.zero;

        private bool IsExpired => Time.realtimeSinceStartup - _loadedTime > ExpireSeconds;

        #region Functions -> Public

        public void Request()
        {
            if (_isLoading || _isShowing || !Ads.IsInitialized)
                return;

            if (_ad != null)
            {
                if (!IsExpired)
                    return;

                _ad.Destroy();
                _ad = null;
            }

            string adUnitId = AdsSos.GetUnitId(AdsFormat.Native);
            if (string.IsNullOrEmpty(adUnitId))
                return;

            _isLoading = true;
            _adUnitId = adUnitId;

#if UNITY_EDITOR
            LoadPlaceholderAsync().Forget();
#else
            var options = new NativeAdOptions
            {
                AdChoicesPlacement = AdsSos.NativeAdChoicesPlacement,
                MediaAspectRatio = MediaAspectRatio.Any,
            };

            NativeOverlayAd.Load(adUnitId, new AdRequest(), options,
                (ad, error) => Ads.RunOnMainThread(() => Ad_Loaded(ad, error)));
#endif
        }

        public bool Show(AdPosition position)
        {
            if (_isShowing)
            {
                _ad.SetTemplatePosition(position);
                return true;
            }

            if (!PrepareShow())
                return false;

            _ad.RenderTemplate(CreateStyle(), position);

            return FinishShow();
        }

        /// <summary>
        /// Fits the template into the screen area <paramref name="target"/> covers right now. It is measured once:
        /// the ad does not follow the target if it moves or resizes afterwards.
        /// </summary>
        public bool Show(RectTransform target)
        {
            if (target == null)
                return false;

            var corners = new Vector3[4];
            target.GetWorldCorners(corners);

            Canvas canvas = target.GetComponentInParent<Canvas>();
            Camera camera = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.rootCanvas.worldCamera
                : null;

            Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);

            // The SDK lays templates out in dp (points on iOS) from the top-left; Unity's screen space is pixels from the bottom-left.
            float scale = GetDeviceScale();
            if (scale <= 0f)
                scale = 1f;

            var sizeInDp = new Vector2Int(Mathf.RoundToInt((max.x - min.x) / scale), Mathf.RoundToInt((max.y - min.y) / scale));
            var positionInDp = new Vector2Int(Mathf.RoundToInt(min.x / scale), Mathf.RoundToInt((Screen.height - max.y) / scale));

            if (sizeInDp.x <= 0 || sizeInDp.y <= 0)
                return false;

            return Show(sizeInDp, positionInDp);
        }

        public void Hide()
        {
            if (!_isShowing)
                return;

            _isShowing = false;

            _ad.Hide();
            _ad.Destroy();
            _ad = null;

            EventChanged?.Invoke();

            Request();
        }

        #endregion

        #region Functions -> Private

        /// <param name="sizeInDp">Width and height in density-independent pixels.</param>
        /// <param name="positionInDp">Top-left corner, from the top-left of the screen, in density-independent pixels.</param>
        private bool Show(Vector2Int sizeInDp, Vector2Int positionInDp)
        {
            if (_isShowing)
            {
                // A rendered template keeps its size; only its position can change.
                _ad.SetTemplatePosition(positionInDp.x, positionInDp.y);
                return true;
            }

            if (!PrepareShow())
                return false;

            _ad.RenderTemplate(CreateStyle(), new AdSize(sizeInDp.x, sizeInDp.y), positionInDp.x, positionInDp.y);

            return FinishShow();
        }

        private bool PrepareShow()
        {
            if (IsReady)
                return true;

            Request();
            return false;
        }

        private bool FinishShow()
        {
            _ad.Show();
            _isShowing = true;

            EventChanged?.Invoke();

            return true;
        }

        private static NativeTemplateStyle CreateStyle()
        {
            return new NativeTemplateStyle
            {
                TemplateId = AdsSos.NativeTemplate == AdsNativeTemplate.Small ? NativeTemplateId.Small : NativeTemplateId.Medium,
            };
        }

        private static float GetDeviceScale()
        {
#if UNITY_EDITOR
            return AdsNativePlaceholder.DeviceScale;
#else
            return MobileAds.Utils.GetDeviceScale();
#endif
        }

        private void Ad_Loaded(NativeAd ad, LoadAdError error)
        {
            _isLoading = false;

            if (error != null || ad == null)
            {
                Ads.LogWarning($"Native failed to load: {error?.GetMessage()}");
                RetryAsync().Forget();
                return;
            }

            Ads.Log("Native loaded");

            _ad = ad;
            _loadedTime = Time.realtimeSinceStartup;
            _retryAttempt = 0;

            string adUnitId = _adUnitId;
            ad.OnAdPaid += adValue => Ads.RunOnMainThread(() =>
                Ads.RaisePaid(new AdsRevenue(AdsFormat.Native, adUnitId, Ads.GetAdSourceName(ad.GetResponseInfo), adValue)));
        }

#if UNITY_EDITOR
        // Never within the call, like a real load: Hide() requests the next ad and often runs from the OnDisable of
        // a page whose scene is closing, where Unity reports any GameObject created as not cleaned up.
        private async UniTaskVoid LoadPlaceholderAsync()
        {
            bool cancelled = await UniTask.NextFrame(Application.exitCancellationToken).SuppressCancellationThrow();

            if (!cancelled)
                Ad_Loaded(AdsNativePlaceholder.Create(), null);
        }
#endif

        private async UniTaskVoid RetryAsync()
        {
            float delay = Ads.GetRetryDelay(_retryAttempt++);

            bool cancelled = await UniTask
                .Delay(TimeSpan.FromSeconds(delay), DelayType.Realtime, cancellationToken: Application.exitCancellationToken)
                .SuppressCancellationThrow();

            if (!cancelled)
                Request();
        }

        #endregion
    }
}

#endif
