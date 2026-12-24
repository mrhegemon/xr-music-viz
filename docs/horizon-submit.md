# Horizon store listing

Paste text and the clicks only you can make for one Meta Horizon app. Application id: `com.mrhegemon.xrmusicviz`.

This page does not log in, does not upload a build, and does not submit the app. Button labels are the ones in Meta's publish docs as of 9 Dec 2026.

The [privacy policy](https://github.com/mrhegemon/xr-music-viz/blob/main/docs/privacy.md) is publicly readable.

## Listing copy

Paste each block as-is. Limits are Meta's: name 40, short description 500, long description 1500.

### Name

```
Vibe Vision
```

### Short description

```
Overhead visuals for Quest that react to the microphone or a built-in demo tone. Audio is analysed in memory on the headset. It is not recorded, stored, or uploaded. Hearing other apps is optional.
```

### Long description

```
Vibe Vision is a music visualizer for Meta Quest. Scenes hang in the room, and Room Surfaces stands spectrum bars on the floor, tables and walls. You can stand in passthrough or in a simple virtual room.

The microphone is analysed in memory on the headset. It is not recorded. It is not written to a file. It is not stored. It is not uploaded. There is no account and no server. Closing the app drops the samples. If you deny the microphone, a built-in demo tone keeps the visuals moving.

Hearing other apps is optional. Skip the system prompt and the app still runs, on the microphone or the demo tone.

This store build starts on that demo tone and the microphone. Hands can poke and pinch the panel. Controllers can aim at it. You can pin the panel and recenter it.

Some visuals flash on the beat, including hard cuts and bloom. This build has no flash limiter.

Seventy-four visuals and six palettes. Backgrounds are a solid void, a gradient dome, a synthwave horizon, and passthrough. Passthrough uses OpenXR. The app does not declare the Android camera permission.
```

### Category

```
Apps
```

Primary genre **Media**. Media app type **Music & Audio**.

### Age

```
13+ / Teen
```

On age-group self-certification choose **Teens and Adults (13+)**. This is not a kids app. Do not choose **Children (under 13)**. Do not choose **Mixed Ages** for this build. That group has to call the Get Age Category API, and this app does not.

### Comfort

```
Moderate
```

Do not select **Comfortable**. No worn session is on record, so do not claim a lower comfort rating.

### Microphone permission reason

Paste this if the form asks why `RECORD_AUDIO` is in the manifest, and paste it again into **Notes for the Reviewer**.

```
RECORD_AUDIO lets the visuals react to the microphone. Audio is analysed in memory on the device. It is not recorded, stored, or uploaded. If the microphone is denied, a built-in demo tone still runs. Loopback, which hears other apps after the system prompt, is optional and is not required to install or to use the app. CAMERA is not declared. If the form also lists MODIFY_AUDIO_SETTINGS, the app does not change the system volume.
```

### Leave these out of every field

- Do not claim there is no flashing, and do not answer a questionnaire that way. Hard Cut Burst and Bloom Nova flash with the beat. A flash limiter is not in this build.
- Do not claim the sample tracks are included, and do not claim they are CC0. A store build leaves them out and starts on the demo tone. The tags are in [LICENSING.md](LICENSING.md).
- Loopback is optional. Do not claim the app needs other apps' audio.
- Audio is analysed in memory. Do not claim it is recorded, stored, or uploaded.

## Clicks

Use the existing **Vibe Vision** app in the developer dashboard.

1. Open [https://developers.meta.com/vr/manage/](https://developers.meta.com/vr/manage/) and sign in with the Meta account that administers the developer org.
2. Click **My Apps**, then click **Vibe Vision**. If setting up a fresh publisher account that owns the app, create a Meta Horizon Store app called `Vibe Vision`.
3. Confirm the app is in the intended organization.
4. Open **Distribution** to find the release channels.
5. Upload the release-signed Quest APK to **Alpha** for device validation.
6. Open the app's listing after the build is ready for review.
7. In the left-side navigation, expand **Distribution** and click **App Submissions**.
8. If there is no submission row, click **Create New**.
9. Click the submission, then click the **App Metadata** tab.
10. Click **Name**. Paste the name, the short description, and the long description. Click **Save Changes**.
11. Click **Categorization**. Set **Category** to **Apps**. Set the primary genre to **Media**, and the Media app type to **Music & Audio**.
12. Click **Specs**. Set **Comfort Level** to **Moderate**. Click **Save Changes**.
13. Click **Details**. In **Privacy Policy**, paste the public https URL of the hosted privacy page. Click **Save Changes**.
14. Click **Assets** only when you have separate store art that matches Meta's asset guidelines. Click **Save Changes** if you add any. The PNG in this repo is not that upload.
15. Click **Content Rating**. Enter the **Developer Contact Email** you share with IARC, and complete the questionnaire. Where it asks about flashing lights or patterns, do not answer that there are none. Click **Save Changes**.
16. After a production build is attached, click **My Apps**, click the app, and in **App Product Detail Page** click **Production Build**. In **Age Group Self-Certification**, choose **Teens and Adults (13+)**. Click **Confirm age group**.
17. Click **Distribution**, then **Builds**, and open the build. **Package Name** must read `com.mrhegemon.xrmusicviz`.
18. On the pricing step, choose free or paid yourself. This page does not set a price.
19. Open the **Submission** tab. Paste the microphone reason into **Notes for the Reviewer**. If a permission prompt asks for the `RECORD_AUDIO` use case, paste the same reason there. Click **Save Changes**.
20. Click **Submit for Review** only after the privacy URL loads in a browser with no login.

Step 16 and step 17 happen only once a build is on the app. This page does not upload one. Do not upload a phone or Android XR package to this Horizon app.

### Where the privacy URL goes

It goes in **App Metadata**, on **Details**, in the field labeled **Privacy Policy**.

Paste the [public Vibe Vision privacy policy](https://github.com/mrhegemon/xr-music-viz/blob/main/docs/privacy.md) and verify it opens without signing in.

See the [store release guide](store/release.md) for PICO, Google Play and iOS.

## Icon

![Square icon, a ring of spectrum bars around an amber disc](store/icon-1024.png)

`docs/store/icon-1024.png` is an original 1024×1024 PNG drawn for this repo. Unity's iOS App Store icon is assigned in the project settings. Check the Media section in the Horizon dashboard for the listing artwork it requires.
