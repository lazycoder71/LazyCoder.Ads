#if LAZYCODER_ADMOB

using GoogleMobileAds.Api;

namespace LazyCoder.Ads
{
    /// <summary>
    /// One paid impression, in the shape analytics (Firebase <c>ad_impression</c>, Adjust, AppsFlyer…) expect.
    /// </summary>
    public readonly struct AdsRevenue
    {
        public AdsFormat Format { get; }

        public string AdUnitId { get; }

        /// <summary>
        /// Network that served the ad (e.g. "AdMob Network"), null when the SDK does not report it.
        /// </summary>
        public string AdSource { get; }

        /// <summary>
        /// Revenue in <see cref="CurrencyCode"/> units (AdMob reports micros; this is already divided).
        /// </summary>
        public double Value { get; }

        public string CurrencyCode { get; }

        public AdValue.PrecisionType Precision { get; }

        public AdsRevenue(AdsFormat format, string adUnitId, string adSource, AdValue adValue)
        {
            Format = format;
            AdUnitId = adUnitId;
            AdSource = adSource;
            Value = adValue.Value / 1_000_000d;
            CurrencyCode = adValue.CurrencyCode;
            Precision = adValue.Precision;
        }
    }
}

#endif
