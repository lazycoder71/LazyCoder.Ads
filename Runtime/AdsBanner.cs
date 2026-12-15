#if LAZYCODER_ADMOB

using System;
using Cysharp.Threading.Tasks;
using GoogleMobileAds.Api;
using UnityEngine;

namespace LazyCoder.Ads
{
    /// <summary>
    /// One anchored adaptive banner, created on first show and kept (hidden) between shows so it does not reload.
    /// </summary>
    internal sealed class AdsBanner
    {
        private BannerView _view;
        private string _adUnitId;
        private bool _isVisible;
        private bool _isLoaded;
        private int _retryAttempt;

        public event Action EventChanged;

        public bool IsShowing => _view != null && _isVisible && _isLoaded;

        public float HeightInPixels => IsShowing ? _view.GetHeightInPixels() : 0f;

        #region Functions -> Public

        public void Show()
        {
            _isVisible = true;

            if (_view == null)
            {
                Create();
                return;
            }

            if (!_isLoaded)
                return;

            _view.Show();
            EventChanged?.Invoke();
        }

        public void Hide()
        {
            _isVisible = false;

            if (_view == null)
                return;

            _view.Hide();
            EventChanged?.Invoke();
        }

        public void Destroy()
        {
            if (_view == null)
                return;

            _view.Destroy();
            _view = null;
            _isLoaded = false;
            _retryAttempt = 0;

            EventChanged?.Invoke();
        }

        #endregion

        #region Functions -> Private

        private void Create()
        {
            _adUnitId = AdsSos.GetUnitId(AdsFormat.Banner);
            if (string.IsNullOrEmpty(_adUnitId))
                return;

            AdSize size = AdSize.GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth(AdSize.FullWidth);

            BannerView view = new BannerView(_adUnitId, size, AdsSos.BannerPosition);
            view.OnBannerAdLoaded += () => Ads.RunOnMainThread(() => View_Loaded(view));
            view.OnBannerAdLoadFailed += error => Ads.RunOnMainThread(() => View_LoadFailed(view, error));
            view.OnAdPaid += adValue => Ads.RunOnMainThread(() => View_Paid(view, adValue));

            _view = view;
            _isLoaded = false;

            view.LoadAd(new AdRequest());
        }

        private void View_Loaded(BannerView view)
        {
            if (view != _view)
                return;

            Ads.Log("Banner loaded");

            _isLoaded = true;
            _retryAttempt = 0;

            // A banner shows itself as soon as it loads; hide it again if nobody asked for it meanwhile.
            if (!_isVisible)
                view.Hide();

            EventChanged?.Invoke();
        }

        private void View_LoadFailed(BannerView view, LoadAdError error)
        {
            if (view != _view)
                return;

            Ads.LogWarning($"Banner failed to load: {error?.GetMessage()}");

            RetryAsync(view).Forget();
        }

        private void View_Paid(BannerView view, AdValue adValue)
        {
            Ads.RaisePaid(new AdsRevenue(AdsFormat.Banner, _adUnitId, Ads.GetAdSourceName(view.GetResponseInfo), adValue));
        }

        private async UniTaskVoid RetryAsync(BannerView view)
        {
            float delay = Ads.GetRetryDelay(_retryAttempt++);

            bool cancelled = await UniTask
                .Delay(TimeSpan.FromSeconds(delay), DelayType.Realtime, cancellationToken: Application.exitCancellationToken)
                .SuppressCancellationThrow();

            if (!cancelled && view == _view)
                view.LoadAd(new AdRequest());
        }

        #endregion
    }
}

#endif
