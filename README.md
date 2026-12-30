<p align="center">
  <a>
    <img alt="Made With Unity" src="https://img.shields.io/badge/made%20with-Unity-57b9d3.svg?logo=Unity">
  </a>
  <a>
    <img alt="License" src="https://img.shields.io/github/license/lazycoder71/LazyCoder.Ads?logo=github">
  </a>
  <a>
    <img alt="Last Commit" src="https://img.shields.io/github/last-commit/lazycoder71/LazyCoder.Ads?logo=Mapbox&color=orange">
  </a>
  <a>
    <img alt="Repo Size" src="https://img.shields.io/github/repo-size/lazycoder71/LazyCoder.Ads?logo=VirtualBox">
  </a>
  <a>
    <img alt="Last Release" src="https://img.shields.io/github/v/release/lazycoder71/LazyCoder.Ads?include_prereleases&logo=Dropbox&color=yellow">
  </a>
</p>

# Overview

Ads solution for Unity.

# Installation

1. Open the Package Manager from Window > Package Manager.
2. Click the "+" button > Add package from git URL.
3. Enter the following URL:

```
https://github.com/lazycoder71/LazyCoder.Ads.git
```


# Requirements

- [Google Mobile Ads Unity plugin](https://github.com/googleads/googleads-mobile-unity) (`com.google.ads.mobile`, 11.x), with the AdMob app ids filled in **Assets > Google Mobile Ads > Settings**.
- LazyCoder Core, LazyCoder SO and UniTask.

Every script is wrapped in `#if LAZYCODER_ADMOB`, a version define the assembly sets only when `com.google.ads.mobile` is installed: without the plugin the package compiles to nothing (and code calling `Ads` will not compile either).

# Setup

The config is `AdsSos`, created on first use at `Assets/Resources/ScriptableObjectSingleton/LazyCoder.Ads.AdsSos.asset`:

- **Use Test Ads**: replaces the unit ids with Google's test units in the editor and development builds; release builds always use the real units.
- **Android / Ios**: banner, interstitial, rewarded, app open and native unit ids. Leave a format empty to never load it.
- **Native Template** (Small / Medium) and **Native Ad Choices Placement**.
- **Banner Position**, **Interstitial Start Delay** (seconds after the game starts before the first interstitial, 120 by default), **Interstitial Interval** (seconds since the last full-screen ad), **App Open On Resume**, **Retry Delay Max**.
- **Consent Debug Geography** and **Test Device Ids**: test the consent form and get test ads on real devices (editor and development builds only).

# Use

## Initialization

```csharp
await Ads.InitAsync();
```

Shows the UMP consent form when the player's region requires it, initializes the SDK, then preloads every format. Each format reloads after it is shown and retries failed loads with a backoff, so the game only asks and shows.

## Banner

```csharp
Ads.ShowBanner();
Ads.HideBanner();
```

An anchored adaptive banner, kept alive while hidden. `Ads.BannerHeightInPixels` and `Ads.EventBannerChanged` let UI make room for it.

## Native

```csharp
Ads.ShowNative(AdPosition.Bottom);   // template at its natural size, pinned to an edge
Ads.ShowNative(slotRectTransform);   // fitted into an empty slot of your UI
Ads.HideNative();
```

A native overlay drawn by the SDK with Google's Small or Medium template, on top of the game, on Android and iOS. The slot is measured once when shown: the ad does not follow it if it moves. Each hide loads a fresh ad, so check `Ads.IsNativeReady` before showing; `Ads.NativeSizeInPixels` and `Ads.EventNativeChanged` help lay UI out around it.

In the editor, where the SDK draws no native, a placeholder painted with IMGUI stands in: a rough Small / Medium look-alike, over every canvas, at the size and place the real ad would take, with that size in dp written on it. It does not block touches. The Game view is treated as a phone whose short side is 411 dp.

## Interstitial

```csharp
bool shown = await Ads.ShowInterstitialAsync();
```

Returns false without showing when the ad is not loaded yet, or **Interstitial Start Delay** or **Interstitial Interval** has not passed.

## Rewarded

```csharp
if (Ads.IsRewardedReady && await Ads.ShowRewardedAsync())
    GiveReward();
```

Returns true only if the player earned the reward.

## App open

Shown automatically when the player returns to the game (**App Open On Resume**). Call `Ads.ShowAppOpenAsync()` to show it yourself, e.g. after the loading screen. Call `Ads.SkipNextAppOpen()` before sending the player out of the app on purpose (purchase, share, rating).

## Remove ads

```csharp
Ads.IsNoAds = true;
```

Removes banner, native, interstitial and app open ads; rewarded ads stay. It is not saved: set it at startup from the game's own purchase data.

## Privacy options

When `Ads.IsPrivacyOptionsRequired` is true, show a button (e.g. in Settings) that calls `Ads.ShowPrivacyOptionsAsync()`.

## Events

- `Ads.EventFullScreenChanged(bool)`: a full-screen ad opened or closed; pause gameplay and audio.
- `Ads.EventPaid(AdsRevenue)`: every paid impression (format, unit id, ad source, value, currency), for revenue analytics.
