# SWE402 Game Feel Submission

## Student
Name and student ID:

## Run
Unity version: 6000.6.0f1 (starter targets 6000.3.2f1)

Scenes, controls, and instructions:
- `Assets/_Project/Scenes/Before.unity`: the untouched starter, for comparison.
- `Assets/_Project/Scenes/After.unity`: the juiced version.
- Set the Game view to 16:9, press Play and click into the Game view. Move with the mouse, A/D or the arrow keys.
- Every effect is tunable in the Inspector. Camera shake has a global **Intensity** slider on `Main Camera` (0 turns it off).

## Intended feel
Punchy but comfortable arcade. Every hit should land with weight: a freeze-frame, a shattering brick, a rising combo pitch. Motion stays smooth and light, with no harsh or nauseating shake. The HUD should feel physical, like an old mechanical score counter.

## Improvements
All scripts live in `Assets/_Project/Scripts/Juice/`. They subscribe to `GameEvents` and exist only in After, so no gameplay code was changed.

| Improvement | Trigger | Implementation file/object | Purpose |
|---|---|---|---|
| Brick impact | Ball breaks a brick (`BrickDestroyed`) | `BrickShatterModule.cs` and `BrickImpactModule.cs` on **Juice** | The brick flashes, cracks radially from the hit point, expands slightly and dissolves. A short hit-stop, a spark burst and a light shake give the hit weight. |
| Reactive animation | Ball hits the paddle, a wall or a brick | `BallSquash.cs` on **Ball/Visual**, `PaddleRecoil.cs` on **Paddle/Visual** | Squash and stretch on contact, plus a small paddle dip, so impacts read physically. |
| Event-based audio | Paddle, wall, brick, ball lost, game over; music on start | `GameAudio.cs` and `SoundEffect.cs` on **Audio** | Random clip and slight pitch shift per play, rising pitch on brick combos, music ducks under the game-over sound. |
| Interface feedback | Score changes (`ScoreChanged`) | `RollingScoreCounter.cs` on **Canvas/ScoreCounter** | Odometer drums roll with an ease-in, slam into place with a click, then shine and twinkle. GrapeSoda font for score and lives. |
| Additional technique | Ball lost (`BallLost`) | `DeathFeedback.cs` on **FXOverlayCanvas**, `CameraShaker.cs` on **Main Camera** | Quick red vignette and a smooth downward camera dip. |
| Additional technique | Ball moving | `BallTrail.cs` on **Ball** (TrailFX, TrailGlintsFX) | A light particle trail, emitted by distance so it stays even at any frame rate. |

## Playtest and revision
Observation, change, and result:
- **Death tint:** at 35% opacity it read as a solid red screen, because the project renders in Linear colour space. Lowered it to 14% and lightened the centre. Now it's a quick red flash that leaves play readable.
- **Paddle recoil:** the dip finished in about 35 ms, too quick to notice. Slowed the spring from 5.5 to 4 Hz. Now it reads as a soft give.
- **Score drums:** the digits looked small inside the drums. Raised them from size 46 to 54. Now they're easy to read at a glance.
- **Hit effect:** the ring and flash were slightly too big for "small but strong". Shrank both by about 15%. Now the hit is still clear without covering neighbouring bricks.
- **Ball trail:** it was almost invisible. Raised its opacity a little. Now it's a light streak that doesn't distract.
- **Ball and paddle squash:** both felt a bit rubbery. Reduced the ball's squash from 28% to 22% and the paddle's from 18% to 15%. Now the impact is subtle.

## Demonstration video
Link:
https://drive.google.com/file/d/1HMXqk4C5ecfTz8ebi7HIOvn8Bl98zYOZ/view?usp=sharing

## AI use
Tools, contributions, and how you tested/revised the output (or state no AI used):

Claude was used for the following:
- Completing this README
- Certain code orginization and issues solved
- Mesh breaking filter on block break
- Additional components were started individually, claude was consulted afterward to assist and improve segments

## Credits
Starter adapted from [JuiceLab](https://github.com/serkoceyhan/JuiceLab) by Serkan Ceyhan, MIT. See LICENSE and SOURCE.md. Add your other sources here.
