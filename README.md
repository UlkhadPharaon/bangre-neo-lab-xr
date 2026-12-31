# Bangré Néo Lab

**I built a VR science lab with 6DoF and real-time hand tracking on a mid-range Android phone.**

On my TECNO SPARK 40 Pro+, I can lean over the bench, reach for a test tube, pinch it between my fingers and turn my wrist to pour. I knew the movement felt right when I caught myself watching the liquid change colour instead of checking where my virtual fingers were.

[![Phone capture showing the tracked hand moving towards the tubes as the view moves closer to the bench](docs/media/hand-tracking.gif)](docs/media/osmosis.mp4)

*Five seconds from V1. As I lean in, watch the gap between the tubes and the back wall. The green overlay follows my fingers.*

[Try 6DoF + hands · Discovery QA](https://github.com/UlkhadPharaon/bangre-neo-lab-xr/releases/tag/discovery-v1.5.1-qa) · [Download V1](https://github.com/UlkhadPharaon/bangre-neo-lab-xr/releases/tag/v1.0.0) · [Guide en français](docs/fr.md) · [Build from source](docs/build.md)

## What made this hard

The rear camera has two jobs. ARCore needs a clear view of the room to track where I am. The hand detector needs my fingers close enough to see a pinch. When I reach for a tube, my hand can cover the very features the phone uses to keep the bench in place.

I had to keep three things working together on the phone.

- **Move around the bench.** [Camera tracking](Discovery/Assets/NeoXR/Diagnostics/ProviderBench.cs) checks that position and rotation are current. Turn your head, then lean sideways. With six degrees of freedom, you can look past one tube to see the next.
- **Keep the grip steady.** [Hand inference](Discovery/Assets/NeoXR/Diagnostics/DualHandInference.cs) runs on the device. [SpatialHands](Discovery/Assets/NeoXR/Diagnostics/SpatialHands.cs) smooths small movements and responds faster to a deliberate reach. A repeated camera frame can’t trigger a second grab.
- **Make a wrist turn matter.** [Workshop](Discovery/Assets/NeoXR/Diagnostics/Workshop.cs) maps the lift and wrist angle onto a guided path. [ChemistryTank](Discovery/Assets/NeoXR/Diagnostics/ChemistryTank.cs) checks the position of the tube’s lip and the tilt before liquid flows.

## Watch both experiments

Select either phone recording to open the silent MP4. Both demos use French controls.

| [![A tracked hand reaches for a test tube in the osmosis lesson](docs/media/osmosis.jpg)](docs/media/osmosis.mp4) | [![A pinch positions a test tube over the indicator](docs/media/chemistry.jpg)](docs/media/chemistry.mp4) |
| :--- | :--- |
| **[V1 · Osmosis · 2:21](docs/media/osmosis.mp4)** — Watch the learner select a solution, move a tube and see the cell change shape. | **[Discovery · Chemistry · 1:55](docs/media/chemistry.mp4)** — Watch the hand overlay, tracking recovery and colour change as liquid enters the beaker. |

![The virtual lab with a microscope, DNA helix, test tubes and instructor](docs/media/courtyard.jpg)

## Choose an edition

| | V1 · La vie cellulaire | Discovery · Découverte |
| --- | --- | --- |
| Android | [1.0.0 · signed APK](https://github.com/UlkhadPharaon/bangre-neo-lab-xr/releases/tag/v1.0.0) | [1.5.1 · QA APK](https://github.com/UlkhadPharaon/bangre-neo-lab-xr/releases/tag/discovery-v1.5.1-qa) |
| Best for | A guided experiment in French | A short demonstration in English or French |
| Activities | 14 lessons across seven stages, with predictions, hints and a final case | Red blood cells, onion tissue, cellular exchange and colour chemistry |
| Unity project | [V1](V1) | [Discovery](Discovery) |

The two apps install side by side and save progress separately. Discovery uses an Android debug signature for testing. V1 is the signed review build.

## Install on Android

Use a 64-bit ARM Android phone running Android 8 or later. Download the APK from the release page, verify its [SHA-256 checksum](docs/build.md#verify-a-download), then open the APK on the phone. Allow installation from that source if Android prompts you. Hold the phone in landscape.

## Try 6DoF + hands in Discovery

1. On an ARCore-compatible device, open **Settings → 6DOF + hands → Apply and test**. Grant camera access. Enable **Headset** for the split stereo view.
2. Keep your hands out of view. Move the phone slowly sideways facing a well-lit, textured surface. Wait for the three-second countdown.
3. Hold an open palm about 30–45 cm from the rear camera. Point at the target, pinch and release. If tracking drops, move your hand aside to let the camera see the room again.
4. In **Colour chemistry**, watch the first pour, then select **My turn**. For a two-hand demo, open **Explore** in a biology lesson, pinch with both hands and move them apart to enlarge the specimen.

## Try the science lessons

**V1** · Choose **Sans caméra → Commencer → Entrer sans les mains**. Predict the direction of water flow before changing the solution. Compare the red cell across all three baths. Which solution causes it to shrink?

| ![A red blood cell and a prompt about water crossing its membrane](docs/media/lesson.jpg) | ![An animal cell with the nucleus and mitochondria highlighted](docs/media/cell.jpg) |
| --- | --- |
| **Osmosis** · Follow water across the membrane. | **Cell structure** · Find the nucleus and mitochondria. |

**Discovery** · Choose **English → Skip**, open the fourth lesson and watch the first pour. Select **My turn**, pinch the tube, lift it up and right, then turn your wrist. **Pour** runs the assisted movement. Compare the indicator after adding water, vinegar and baking soda. The colours illustrate acidity qualitatively.

| ![Onion cell with the inner contents pulled away from the wall](docs/media/onion.jpg) | ![A particle enclosed inside a translucent cell](docs/media/exchange.jpg) | ![A tube pours bicarbonate into a pink solution](docs/media/indicator.jpg) |
| --- | --- | --- |
| **Onion skin** · Compare before and after. | **Cellular exchange** · Inspect a particle in cross-section. | **Colour chemistry** · Follow the pour and bubbles. |

*The gallery uses Unity previews. The two recordings above show phone sessions.*

V1 stores progress and lesson events locally, including attempts, responses and timestamps. Camera modes use on-device hand models. You can start the touch demo with camera access disabled.

## Inside the Unity projects

- [Discovery](Discovery/Assets/NeoXR/Diagnostics/Discovery.cs) handles language, lessons and exploration. [ChemistryTank](Discovery/Assets/NeoXR/Diagnostics/ChemistryTank.cs) controls the pouring activity.
- [V1 course logic](V1/Assets/NeoXR/Diagnostics/LabCourse.cs) and [French lesson data](V1/Assets/Resources/VieCellulaire.json) connect experiments to assessment.

The [archived Unity runs](docs/tests.md) passed **135/135 V1** and **62/62 Discovery** tests. Tracking, heat and frame rate vary by device. See the [build and test guide](docs/build.md) for the editor setup and hardware checks.

## About the project

I built Bangré Néo Lab through TKS Innovate to give students a way to practise science experiments when access to a physical lab is limited. I’d love [feedback](https://github.com/UlkhadPharaon/bangre-neo-lab-xr/issues/new) from XR developers and educators. When you lean in and pinch, does the tube stay where you expect it to? Include your phone model and the first moment the interaction feels awkward.

**Ulkhad** · Burkina Faso · [GitHub](https://github.com/UlkhadPharaon)

Original project code is available under the [MIT License](LICENSE). [Third-party notices and media credits](NOTICE.md) cover the models, runtime, fonts and audio.
