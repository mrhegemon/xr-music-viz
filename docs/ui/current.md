# Controls and gestures

The Unity player has 80 scenes. The browser player has 12 scenes and a separate immersive WebXR particle view. They use different gestures for changing what you see.

## Native headset

![Camera-aligned Unity preview of the headset controls](images/controls-preview.png)

The upper right shows the input detected on each side. A tracked hand takes precedence on that side, with an independently tracked controller as a fallback. The current scene and audio source sit above the controls. The three bars show bass, mids and treble. The tempo is an estimate.

| Controls | What to do |
| --- | --- |
| Previous and Next | Step through the native scene collection. |
| Palette and Backdrop | Cycle colors and surroundings. The smaller labels show the current choices. |
| Audio | Read the next input below the label before selecting it. The microphone and system capture can prompt for permission. |
| Feel | Cycle Calm, Normal and Live. Calm reduces flashing and disables beat bursts. |
| Pads and Beat | Open the eight drum and chord pads or start and stop the generated rhythm. These controls select Arcane Synth. |
| Recenter and Pin | Bring the controls and scene back, or lock the sculpture against accidental grabs. Recenter also unlocks the scene. |
| Hide and Privacy | Put the panel away or open the privacy policy in the browser. |

Point at a button to see its hint, then pinch or pull a trigger. At close range, touch it and draw back before pressing again. A direct poke takes priority over the same hand’s ray. After tracking drops, open your fingers or release the trigger to re-arm.

**Bring back the panel.** Hold your left palm toward your eyes for about 0.4 seconds. Turn away briefly to prepare for another summon. The controller Menu button also restores a hidden panel.

**Switch scenes.** Pinch with your right hand clear of the controls, sweep sideways at least 10 cm and release within half a second. A leftward swipe goes back. The right stick moves one scene per deflection. The left stick changes Feel.

**Play a note.** With Arcane Synth active, pinch and hold still in open space for about 0.3 seconds. Once the harp starts, move vertically for pitch and sideways for tone. A held note cannot turn into a scene change. Grab close to the sculpture instead to move it or use two hands to resize it.

## Native desktop and phone

Select the scene thumbnail or name to browse all 80 previews. A check marks the current scene and audio input. Play controls the synth beat or the current file. The speaker button restores the previous volume after mute. Phones use their hardware volume buttons. Open **Look** to adjust colors and intensity. The question mark recalls the controls.

On a phone, tap the scene to hide or restore the dock. Drag to orbit and pinch to zoom outside AR. In creature scenes a drag touches the creatures. In AR, walk around or choose **Look → Recenter**. On desktop, hover for shortcut hints or see the [full keyboard list](../../README.md#controls).

## Browser and WebXR

Start with **Start audio**. The dock shows the selected scene, input and palette. Choose **Pads** for the drum and chord deck. For the desktop harp, turn on **Air harp** or hold Shift while dragging.

In the immersive WebXR view, a quick left pinch or trigger selects the previous palette, and right selects the next one. Both strike a chord. With Arcane Synth, a tracked right hold starts the harp. Releasing, losing the pose or leaving the session ends the note.

## Test evidence and device checks

The image above is a flat Linux Unity capture. The [older device photos and simulator walkthroughs](index.md) predate this panel. The desktop player runs the button checks with virtual input. For portrait coverage, add `-uiHandheld -uiCaptureSize 390x844` to the development player's `-uiSelfTest` command. The browser tests simulate select events and pose loss. These checks cannot measure physical comfort or tracking accuracy.

On each target headset, record the OS and build, then verify the following.

1. Use each hand and each controller separately. Mix inputs if the runtime supports it. Cover one hand, then uncover it with fingers still pinched. Verify no action fires on return.
2. Poke once and slide sideways across a row. Check that only the first button fires. Repeat at a button boundary and with an aim ray pointed elsewhere.
3. Try a swipe in each direction, a stationary hold and a slow diagonal movement. Check that a sustained note never advances the scene. Interrupt a note with the system menu and confirm silence.
4. Reach all eight pads while seated, then standing. Grab and release the scene with either hand and with both. Verify Pin, Hide and palm recovery.
5. Check microphone denial and recovery, visual comfort in Calm, hand jitter, audio latency and frame timing. Report hardware results separately from simulator captures.
