#if LAZYCODER_ADMOB

using System;
using GoogleMobileAds.Api;

namespace LazyCoder.Ads
{
    internal sealed class AdsInterstitial : AdsFullScreen<InterstitialAd>
    {
        public AdsInterstitial() : base(AdsFormat.Interstitial)
        {
        }

        #region Functions -> Protected

        protected override void Load(string adUnitId, AdRequest request, Action<InterstitialAd, LoadAdError> callback)
        {
            InterstitialAd.Load(adUnitId, request, callback);
        }

        protected override bool CanShow(InterstitialAd ad)
        {
            return ad.CanShowAd();
        }

        protected override void Show(InterstitialAd ad)
        {
            ad.Show();
        }

        protected override void Destroy(InterstitialAd ad)
        {
            ad.Destroy();
        }

        protected override ResponseInfo GetResponseInfo(InterstitialAd ad)
        {
            return ad.GetResponseInfo();
        }

        protected override void Bind(InterstitialAd ad)
        {
            ad.OnAdFullScreenContentClosed += OnClosed;
            ad.OnAdFullScreenContentFailed += OnFailed;
            ad.OnAdPaid += adValue => OnPaid(ad, adValue);
        }

        #endregion
    }
}

#endif
