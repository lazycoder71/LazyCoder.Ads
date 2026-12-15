#if LAZYCODER_ADMOB

using System;
using Cysharp.Threading.Tasks;
using GoogleMobileAds.Api;
using UnityEngine;

namespace LazyCoder.Ads
{
    /// <summary>
    /// Load / retry / show / reload cycle shared by every full-screen format. The SDK gives interstitial,
    /// rewarded and app open ads no common base type, so each subclass only forwards to its own ad class.
    /// </summary>
    internal abstract class AdsFullScreen<TAd> where TAd : class
    {
        private readonly AdsFormat _format;

        private TAd _ad;
        private string _adUnitId;
        private float _loadedTime;
        private bool _isLoading;
        private int _retryAttempt;
        private UniTaskCompletionSource<bool> _showSource;

        protected AdsFullScreen(AdsFormat format)
        {
            _format = format;
        }

        /// <summary>
        /// A loaded ad stops filling after this long, so it is reloaded instead of shown.
        /// </summary>
        protected virtual float ExpireSeconds => 3600f;

        /// <summary>
        /// What <see cref="ShowAsync"/> returns once the ad is closed.
        /// </summary>
        protected virtual bool ShowResult => true;

        public bool IsReady => _ad != null && !IsExpired && CanShow(_ad);

        public bool IsShowing => _showSource != null;

        private bool IsExpired => Time.realtimeSinceStartup - _loadedTime > ExpireSeconds;

        #region Functions -> Public

        public void Request()
        {
            if (_isLoading || IsShowing || !Ads.IsInitialized)
                return;

            if (_ad != null)
            {
                if (!IsExpired)
                    return;

                Destroy(_ad);
                _ad = null;
            }

            string adUnitId = AdsSos.GetUnitId(_format);
            if (string.IsNullOrEmpty(adUnitId))
                return;

            _isLoading = true;
            _adUnitId = adUnitId;

            Load(adUnitId, new AdRequest(), (ad, error) => Ads.RunOnMainThread(() => Ad_Loaded(ad, error)));
        }

        public async UniTask<bool> ShowAsync()
        {
            if (IsShowing)
                return false;

            if (!IsReady)
            {
                Request();
                return false;
            }

            // An ad shows once: take it so a reload can start the moment it closes.
            TAd ad = _ad;
            _ad = null;

            var showSource = new UniTaskCompletionSource<bool>();
            _showSource = showSource;

            bool result;

            try
            {
                Show(ad);
                result = await showSource.Task;
            }
            finally
            {
                _showSource = null;
                Destroy(ad);
                Request();
            }

            return result;
        }

        #endregion

        #region Functions -> Protected

        protected abstract void Load(string adUnitId, AdRequest request, Action<TAd, LoadAdError> callback);

        protected abstract bool CanShow(TAd ad);

        protected abstract void Show(TAd ad);

        protected abstract void Destroy(TAd ad);

        protected abstract ResponseInfo GetResponseInfo(TAd ad);

        /// <summary>
        /// Subscribe the ad's events to <see cref="OnClosed"/>, <see cref="OnFailed"/> and <see cref="OnPaid"/>,
        /// which may be called from any thread.
        /// </summary>
        protected abstract void Bind(TAd ad);

        protected void OnClosed()
        {
            Ads.RunOnMainThread(() => CompleteAsync().Forget());
        }

        protected void OnFailed(AdError error)
        {
            Ads.RunOnMainThread(() =>
            {
                Ads.LogWarning($"{_format} failed to show: {error?.GetMessage()}");

                _showSource?.TrySetResult(false);
            });
        }

        protected void OnPaid(TAd ad, AdValue adValue)
        {
            string adUnitId = _adUnitId;

            Ads.RunOnMainThread(() =>
                Ads.RaisePaid(new AdsRevenue(_format, adUnitId, Ads.GetAdSourceName(() => GetResponseInfo(ad)), adValue)));
        }

        #endregion

        #region Functions -> Private

        private void Ad_Loaded(TAd ad, LoadAdError error)
        {
            _isLoading = false;

            if (error != null || ad == null)
            {
                Ads.LogWarning($"{_format} failed to load: {error?.GetMessage()}");
                RetryAsync().Forget();
                return;
            }

            Ads.Log($"{_format} loaded");

            _ad = ad;
            _loadedTime = Time.realtimeSinceStartup;
            _retryAttempt = 0;

            Bind(ad);
        }

        private async UniTaskVoid RetryAsync()
        {
            float delay = Ads.GetRetryDelay(_retryAttempt++);

            bool cancelled = await UniTask
                .Delay(TimeSpan.FromSeconds(delay), DelayType.Realtime, cancellationToken: Application.exitCancellationToken)
                .SuppressCancellationThrow();

            if (!cancelled)
                Request();
        }

        private async UniTaskVoid CompleteAsync()
        {
            // The reward callback can land after the close event; give it a frame before reading ShowResult.
            await UniTask.Yield();

            _showSource?.TrySetResult(ShowResult);
        }

        #endregion
    }
}

#endif
