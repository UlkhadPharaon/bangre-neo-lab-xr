# Bangré Néo Lab

**An Android XR science lab built in Burkina Faso.** Predict what will happen to a red blood cell, test it at a virtual bench, then explain what changed. Explore in French or English using a phone, with optional gaze and hand controls.

[Download V1](https://github.com/UlkhadPharaon/bangre-neo-lab-xr/releases/tag/v1.0.0) · [Try Discovery QA](https://github.com/UlkhadPharaon/bangre-neo-lab-xr/releases/tag/discovery-v1.5.1-qa) · [Guide en français](docs/fr.md) · [Build from source](docs/build.md)

![Inside the V1 lab at sunset, with a brass microscope, a DNA helix, a rack of solutions and the virtual instructor](docs/media/courtyard.jpg)

## Watch the lab in use

Two silent phone recordings with French controls. Select a thumbnail to open the MP4. GitHub may offer a download.

| [![A tracked hand reaches for a test tube in the osmosis lesson](docs/media/osmosis.jpg)](docs/media/osmosis.mp4) | [![A pinch positions a test tube over the indicator](docs/media/chemistry.jpg)](docs/media/chemistry.mp4) |
| :--- | :--- |
| **[V1 · Osmosis · 2:21](docs/media/osmosis.mp4)** — Watch the learner select a solution, move a tube and see the cell change shape. | **[Discovery · Chemistry · 1:55](docs/media/chemistry.mp4)** — Watch the hand overlay, tracking recovery and colour change as liquid enters the beaker. |

## Choose an edition

| | V1 · La vie cellulaire | Discovery · Découverte |
| --- | --- | --- |
| Android | [1.0.0 · signed APK](https://github.com/UlkhadPharaon/bangre-neo-lab-xr/releases/tag/v1.0.0) | [1.5.1 · QA APK](https://github.com/UlkhadPharaon/bangre-neo-lab-xr/releases/tag/discovery-v1.5.1-qa) |
| Best for | A guided experiment in French | A short demonstration in English or French |
| Activities | 14 lessons across seven stages, with predictions, hints and a final case | Red blood cells, onion tissue, cellular exchange and colour chemistry |
| Unity project | [V1](V1) | [Discovery](Discovery) |

The two apps install side by side and save progress separately. Discovery uses an Android debug signature for testing. V1 is the signed review build.

## Try a lesson

Use a 64-bit ARM Android phone running Android 8 or later. Download the APK from the release page, verify its [SHA-256 checksum](docs/build.md#verify-a-download), then open the APK on the phone. Allow installation from that source if Android prompts you. Hold the phone in landscape.

**V1** · Choose **Sans caméra → Commencer → Entrer sans les mains**. Predict the direction of water flow before changing the solution. Compare the red cell across all three baths. Which solution causes it to shrink?

| ![A red blood cell and a prompt about water crossing its membrane](docs/media/lesson.jpg) | ![An animal cell with the nucleus and mitochondria highlighted](docs/media/cell.jpg) |
| --- | --- |
| **Osmosis** · Follow water across the membrane. | **Cell structure** · Find the nucleus and mitochondria. |

**Discovery** · Choose **English → Skip**, open the fourth lesson and watch the first pour. Select **My turn**, drag the tube up and right, or use **Pour**. Compare the indicator after adding water, vinegar and baking soda. The colours illustrate acidity qualitatively.

| ![Onion cell with the inner contents pulled away from the wall](docs/media/onion.jpg) | ![A particle enclosed inside a translucent cell](docs/media/exchange.jpg) | ![A tube pours bicarbonate into a pink solution](docs/media/indicator.jpg) |
| --- | --- | --- |
| **Onion skin** · Compare before and after. | **Cellular exchange** · Inspect a particle in cross-section. | **Colour chemistry** · Follow the pour and bubbles. |

*The gallery uses Unity previews. The two recordings above show phone sessions.*

V1 stores progress and lesson events locally, including attempts, responses and timestamps. Camera modes use on-device hand models. You can start the touch demo with camera access disabled.

## Explore the XR implementation

Try touch first. For hand input in Discovery, open **Settings → 6DOF + hands → Apply and test**. Grant camera access, point the rear camera at a well-lit textured surface and wait for the countdown. Bring an open palm into view, point and pinch. If tracking drops, move your hand aside so the camera can see the room. Gaze and touch offer fallback controls. Positional tracking also depends on ARCore support.

- [Hand inference](Discovery/Assets/NeoXR/Diagnostics/DualHandInference.cs) and [spatial hands](Discovery/Assets/NeoXR/Diagnostics/SpatialHands.cs) connect camera input to interaction.
- [Discovery](Discovery/Assets/NeoXR/Diagnostics/Discovery.cs) handles language, lessons and exploration. [ChemistryTank](Discovery/Assets/NeoXR/Diagnostics/ChemistryTank.cs) controls the pouring activity.
- [V1 course logic](V1/Assets/NeoXR/Diagnostics/LabCourse.cs) and [French lesson data](V1/Assets/Resources/VieCellulaire.json) connect experiments to assessment.

The [archived Unity runs](docs/tests.md) passed **135/135 V1** and **62/62 Discovery** tests. Tracking, heat and frame rate vary by device. See the [build and test guide](docs/build.md) for the editor setup and hardware checks.

## About the project

I built Bangré Néo Lab through TKS Innovate to give students a way to practise science experiments when access to a physical lab is limited. I’m especially interested in [feedback](https://github.com/UlkhadPharaon/bangre-neo-lab-xr/issues/new) on where a gesture becomes difficult, which visual cues help explain the science, and how the lab performs on other phones.

**Ulkhad** · Burkina Faso · [GitHub](https://github.com/UlkhadPharaon)

Original project code is available under the [MIT License](LICENSE). [Third-party notices and media credits](NOTICE.md) cover the models, runtime, fonts and audio.
