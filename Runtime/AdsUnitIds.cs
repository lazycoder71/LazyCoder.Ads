#if LAZYCODER_ADMOB

using System;
using UnityEngine;

namespace LazyCoder.Ads
{
    [Serializable]
    public class AdsUnitIds
    {
        // Google's public test units: always fill, never count as invalid traffic.
        public static readonly AdsUnitIds TestAndroid = new()
        {
            _banner = "ca-app-pub-3940256099942544/9214589741",
            _interstitial = "ca-app-pub-3940256099942544/1033173712",
            _rewarded = "ca-app-pub-3940256099942544/5224354917",
            _appOpen = "ca-app-pub-3940256099942544/9257395921",
            _native = "ca-app-pub-3940256099942544/2247696110",
        };

        public static readonly AdsUnitIds TestIos = new()
        {
            _banner = "ca-app-pub-3940256099942544/2435281174",
            _interstitial = "ca-app-pub-3940256099942544/4411468910",
            _rewarded = "ca-app-pub-3940256099942544/1712485313",
            _appOpen = "ca-app-pub-3940256099942544/5575463023",
            _native = "ca-app-pub-3940256099942544/3986624511",
        };

        [SerializeField] private string _banner;
        [SerializeField] private string _interstitial;
        [SerializeField] private string _rewarded;
        [SerializeField] private string _appOpen;
        [SerializeField] private string _native;

        #region Functions -> Public

        public string Get(AdsFormat format)
        {
            return format switch
            {
                AdsFormat.Banner => _banner,
                AdsFormat.Interstitial => _interstitial,
                AdsFormat.Rewarded => _rewarded,
                AdsFormat.AppOpen => _appOpen,
                AdsFormat.Native => _native,
                _ => null,
            };
        }

        #endregion
    }
}

#endif
