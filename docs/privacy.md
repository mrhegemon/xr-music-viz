# Vibe Vision privacy policy

Vibe Vision has no account or app server. The app does not share camera or audio data with the developer or third parties. The operating system manages camera and microphone permissions, and you can revoke them in system settings.

## Audio

The microphone, and on Android and Quest the system-audio capture you accept in the system prompt, is analysed in memory to drive the visuals.

It is not recorded. It is not written to a file. It is not stored. It is not uploaded. There is no analytics identifier.

Closing the app drops the in-memory samples. Denying the microphone leaves the built-in demo signal.

iOS and visionOS use the microphone or the demo signal. If the Android or headset build offers system audio, you can choose another source or stop sharing in the system controls. The app runs without system audio.

## Camera and tracking

On compatible Android phones and iPhones, the camera provides the augmented reality view and helps the device place visuals. On compatible headsets, the operating system supplies passthrough and tracking. Vibe Vision uses tracking to place visuals and interpret gestures, where supported. The app does not save or transmit camera images or tracking data.

## Deletion requests

Nothing is retained, so there is nothing to delete. A request to delete personal data is answered by confirming that: the app keeps no audio, no account, and no identifier that could be erased. Send the request to the contact address on the store listing. The reply is that confirmation. There is no export, because nothing is held.

## Age rating

Rate the app **13+ / Teen**. It is not a kids app, and it is not in a children's or Made for Kids program.

There is no account, no chat, and no advertising. There is a microphone.

The visuals include beat flashes, including Hard Cut Burst and Bloom Nova. A flash limiter is not in this build. Do not answer a questionnaire with "no flashing."

On Meta, use the 13+ or mixed-ages group, not the children group. Set comfort to **Moderate** until a worn session is on record. Do not claim a lower comfort rating before that.

## Permissions

The Quest / Horizon manifest declares `RECORD_AUDIO` and does not declare `CAMERA`. Passthrough uses OpenXR. `FOREGROUND_SERVICE_MEDIA_PROJECTION` is not declared. Loopback is never required to install or to use the app.

The phone AR manifest also declares `CAMERA` for AR placement. The camera feature is not required to install.

The Android XR manifest declares the microphone and does not declare `CAMERA`.
