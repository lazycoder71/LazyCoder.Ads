#if LAZYCODER_ADMOB

using System;
using GoogleMobileAds.Api;

namespace LazyCoder.Ads
{
    internal sealed class AdsAppOpen : AdsFullScreen<AppOpenAd>
    {
        public AdsAppOpen() : base(AdsFormat.AppOpen)
        {
        }

        // Google: app open ads are valid for four hours after loading.
        protected override float ExpireSeconds => 4f * 3600f;

        #region Functions -> Protected

        protected override void Load(string adUnitId, AdRequest request, Action<AppOpenAd, LoadAdError> callback)
        {
            AppOpenAd.Load(adUnitId, request, callback);
        }

        protected override bool CanShow(AppOpenAd ad)
        {
            return ad.CanShowAd();
        }

        protected override void Show(AppOpenAd ad)
        {
            ad.Show();
        }

        protected override void Destroy(AppOpenAd ad)
        {
            ad.Destroy();
        }

        protected override ResponseInfo GetResponseInfo(AppOpenAd ad)
        {
            return ad.GetResponseInfo();
        }

        protected override void Bind(AppOpenAd ad)
        {
            ad.OnAdFullScreenContentClosed += OnClosed;
            ad.OnAdFullScreenContentFailed += OnFailed;
            ad.OnAdPaid += adValue => OnPaid(ad, adValue);
        }

        #endregion
    }
}

#endif
