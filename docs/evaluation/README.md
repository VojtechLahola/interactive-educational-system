# Does the adaptive test work?

The adaptive test should find out a student's level faster than a test with random questions.
This page describes how it was checked, what was wrong and how it was fixed.

**All results come from simulated students, not from real people.** They show how the algorithm
behaves under the assumptions below. They do not show that the app helps people learn.

## Result

![Error of the estimated level after each test, before and after the improvement](error.svg)

- **The first version did not work well.** The estimated level did not get more accurate with more
  tests. The error after six tests (0.92) was almost as large as if the app said that every student
  is average (about 1.0).
- **The improved version does.** The error falls with every test, to 0.54 after six tests.
- **Adaptive tests need fewer questions than random ones.** After four tests the adaptive version is
  as accurate (0.60) as random questions after six (0.61).

The error is the typical distance (root mean square) between the estimated and the real level.
Real levels have a standard deviation of 1. The chart shows the realistic
scenario: the app against random questions without the answer time.

## Method

10,000 simulated students take one test of six questions in each of the six C# chapters, 36 questions
in total. The simulation uses the same code and the same questions as the app. The real level
of every student is known, so it can be compared with the estimate. The levels come from the normal
distribution with mean 0 and standard deviation 1.

Four versions of the test are compared, on the same students giving the same answers:

- questions chosen by the algorithm, or at random
- the level updated with the answer time, or without it

Assumptions of the realistic scenario:

- A student who does not know the answer guesses it with a chance of 25%.
- The real difficulty of a question differs from the one in the app, with a standard deviation of 0.5.
  The difficulties in the app are only estimates.
- Students answer faster when a question is easy for them. The times also vary at random.

## What was wrong

1. **Guessing was ignored.** The app expected that a weak student almost never answers correctly, but one
   of four options is right by chance. The estimated levels were too high, by 0.50 on average.
   The expected chance now starts at 1 / number of options.
2. **Every answer moved the level by the same large step.** One lucky or unlucky answer late in
   the course changed the level as much as the first one. The step is now `1 / (1 + 0.05 * n)`,
   where `n` is the number of earlier answers.

Both corrections, including the value 0.05, come from Pelánek (2016). They were not tuned on these results.

## Results after six tests

Error of the estimated level in the improved version. Lower is better, and the best value in each row is bold.
The 95% margin of every number is at most 0.02.

| Scenario | Adaptive with time (the app) | Adaptive without time | Random with time | Random without time |
| --- | --- | --- | --- | --- |
| Realistic | **0.541** | 0.553 | 0.622 | 0.609 |
| Difficulties in the app are exact | **0.539** | 0.540 | 0.632 | 0.609 |
| Answer time does not depend on level | 0.560 | **0.553** | 0.618 | 0.609 |
| Nobody guesses | 0.962 | **0.957** | 1.387 | 1.326 |
| Level rises by 0.2 between chapters | **0.597** | 0.667 | 0.719 | 0.706 |

- **Choosing questions adaptively helps in every scenario.**
- **Using the answer time helps only a little.** In the realistic scenario it helps most after the first
  test (0.78 instead of 0.83). After six tests the difference is small. When the time says nothing about
  the level, using it makes the result slightly worse.

## Limits

- Real students may behave differently from the assumptions. The next step is a test with real people.
  The app already stores the expected chance and the time of every answer for this purpose.
- If nobody guesses, the estimated levels are too low (by 0.67 on average) and the error stays high.
- If students learn quickly, the estimate falls behind (by 0.32), because later answers move it less.
- Students answered 68% of the adaptive questions correctly, not the target 75%. A chapter has only 10 to 12
  questions, so there are not enough easy ones for weaker students.

## Run it again

```
dotnet run --project tools/EduSystem.Simulation results.csv
```

The results of both versions are in [before.csv](before.csv) and [after.csv](after.csv). The first
version is in the Git history. Other random students (seeds 7 and 99) gave the same picture, with an
error of 0.54 for the app and 0.61 for random questions without time.

## Source

PELÁNEK, Radek. Applications of the Elo rating system in adaptive educational systems.
*Computers & Education*. 2016. DOI 10.1016/j.compedu.2016.03.017.
https://www.fi.muni.cz/~xpelanek/publications/CAE-elo.pdf
