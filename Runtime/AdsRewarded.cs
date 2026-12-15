#if LAZYCODER_ADMOB

using System;
using GoogleMobileAds.Api;

namespace LazyCoder.Ads
{
    internal sealed class AdsRewarded : AdsFullScreen<RewardedAd>
    {
        private bool _isRewardEarned;

        public AdsRewarded() : base(AdsFormat.Rewarded)
        {
        }

        protected override bool ShowResult => _isRewardEarned;

        #region Functions -> Protected

        protected override void Load(string adUnitId, AdRequest request, Action<RewardedAd, LoadAdError> callback)
        {
            RewardedAd.Load(adUnitId, request, callback);
        }

        protected override bool CanShow(RewardedAd ad)
        {
            return ad.CanShowAd();
        }

        protected override void Show(RewardedAd ad)
        {
            _isRewardEarned = false;

            ad.Show(_ => _isRewardEarned = true);
        }

        protected override void Destroy(RewardedAd ad)
        {
            ad.Destroy();
        }

        protected override ResponseInfo GetResponseInfo(RewardedAd ad)
        {
            return ad.GetResponseInfo();
        }

        protected override void Bind(RewardedAd ad)
        {
            ad.OnAdFullScreenContentClosed += OnClosed;
            ad.OnAdFullScreenContentFailed += OnFailed;
            ad.OnAdPaid += adValue => OnPaid(ad, adValue);
        }

        #endregion
    }
}

#endif
