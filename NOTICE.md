# Attribution and distribution

The [MIT license](LICENSE) covers original project code and associated documentation. The following components retain their own terms. The two Unity projects include the notices distributed with their respective builds.

| Component | Origin and terms |
| --- | --- |
| Hand detection and landmarks | Unity conversion of Google MediaPipe BlazeHand models. [Apache 2.0](Discovery/Assets/Resources/NeoHands/LICENSE.txt) · [Model and CardboardXR attribution](Discovery/Assets/Resources/NeoHands/NOTICE.txt) |
| Hand integration | The project's camera pipeline uses AR Foundation. Parts of the inference and pinch helpers derive from CardboardXR through Rev3. The helpers were adapted to the NeoXR camera pipeline and scheduling code. [CardboardXR](https://github.com/brenpoly/CardboardXR) · [Apache 2.0](V1/Assets/Resources/NeoHands/LICENSE.txt) · [Upstream notices](https://github.com/brenpoly/CardboardXR/blob/HEAD/THIRD_PARTY_NOTICES.md). [V1 attribution](V1/Assets/Resources/NeoHands/NOTICE.txt) · [Native bridge](V1/Tools/HandRuntime) |
| ONNX Runtime | [MIT notice](Discovery/Assets/StreamingAssets/LICENSE-ONNXRUNTIME.txt) |
| ZipDepth | [MIT notice](Discovery/Assets/StreamingAssets/LICENSE-ZipDepth.txt) |
| Lato | [SIL Open Font License](Discovery/Assets/StreamingAssets/Lato-OFL.txt) |
| Unity | Editor, engine and packages retain their respective licenses. [V1 manifest](V1/Packages/manifest.json) · [Discovery manifest](Discovery/Packages/manifest.json) |

## Lessons and audio

The French teaching material draws on [Écoles au Burkina](https://youtube.com/playlist?list=PLODyIFBfIFMeQvmrg29k2UaBChQkiNMov) and [OpenStax Biology 2e](https://openstax.org/details/books/biology-2e). The [project narration notice](V1/Assets/StreamingAssets/NOTICE-VOIX.txt) records the earlier French voice work.

Discovery 1.5.1 uses synthetic French and English narration. The production guide credits 75 OpenAI Sound narration clips and three English onion-lesson lines from Piper Lessac. It also credits OpenAI Sound for the sonic logo, instrumental loops and interface cues. Subtitles provide the intended scientific spelling. Voice timbre changes near the end of the English onion lesson.

The lab artwork, lesson audio, branding, phone captures and compiled applications are provided for this project. The MIT grant applies to the original software and documentation. Preserve applicable component notices when redistributing a build.
