# Interactive educational system in C#

A web app for learning C#, Python and JavaScript. You read short lessons, walk through the code
step by step, and take tests that adapt to how well and how fast you answer.

Bachelor's thesis project: *Interactive Educational System in C# with Knowledge Assessment*
(Interaktivní edukační systém v C# s vyhodnocováním znalostí).

## Features

- Courses in C#, Python and JavaScript with 18 chapters, code walkthroughs and a source for every lesson
- Adaptive tests that follow your level, and practice that brings back the questions you got wrong
- A code editor that runs JavaScript safely in the browser
- Reading progress, private notes and search over all lessons (Ctrl+K)
- Final exam for every course, with a certificate to print
- Statistics, daily streak, activity calendar and achievements
- Light and dark appearance

## Run the app

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```
dotnet run --project src/EduSystem.Web
```

Open http://localhost:5062 and create an account. The SQLite database `edusystem.db` is created
on the first start. No mail server is set up, so the link for a forgotten password is written to
the console.

Run the automated tests with:

```
dotnet test
```

## Teachers

A teacher sees how often each question is answered correctly and how well the algorithm estimates it.
Nobody can become a teacher in the app itself. Create an account first, then run:

```
dotnet run --project src/EduSystem.Web -- make-teacher student@example.com
```

The user has to sign in again and then finds a Teacher link in the header. `remove-teacher` takes the
role away again within a minute.

The page shows only sums, and results stay hidden until three students have answered. The CSV export
has one row for every test answer: a random student number, question key, course, chapter, difficulty,
expected chance, correct (1 or 0), seconds and the day. The student numbers are new in each export, and
there are no user ids, names or emails. In a small group a student could still be recognised by the day
of a test, so do not publish the file without checking it.

## Structure

| Folder | Contents |
| --- | --- |
| `src/EduSystem.Core` | Data model, the adaptive engine and the practice boxes, without any dependency on the web |
| `src/EduSystem.Web` | Blazor pages, services, database and accounts |
| `src/EduSystem.Web/Content` | Lessons, questions and sources as JSON, loaded into the database on start |
| `tests/EduSystem.Tests` | Automated tests |
| `tools/EduSystem.Simulation` | Simulated students that check the adaptive engine |
| `docs/evaluation` | [Results of the check](docs/evaluation/README.md) |

Built with Blazor, ASP.NET Core Identity and Entity Framework Core.

## How the adaptive test works

Every user has a level and every question has a difficulty on the same scale.

1. The expected chance of a correct answer is `g + (1 - g) / (1 + e^(difficulty - level))`, where `g` is
   the chance to guess it, 25% with four options.
2. The app picks the unanswered question whose chance is closest to 75%. Questions from the
   previous test are less likely to come up again.
3. A correct answer raises the level by `step * (1 - chance) * w`, a wrong one lowers it by
   `step * chance`. The step is `1 / (1 + 0.05 * n)`, where `n` is the number of earlier answers.
4. The weight `w` is the expected time divided by the answer time, kept between 0.5 and 1.25,
   so a quick correct answer counts more than a slow one.

Steps 1 and 3 follow the Elo rating system as described by Pelánek (2016), where the 75% target
also comes from. The time weight and the rule about repeated questions are our own.

On simulated students, four adaptive tests were as accurate as six tests with random questions.
The [evaluation](docs/evaluation/README.md) describes the method, the results and their limits.

## How practice works

A question answered wrong in a test comes back on the Practice page. It moves through four boxes with
waits of 1, 3, 7 and 14 days: a correct answer moves it to the next box, a wrong one back to the first.
After a correct answer in the last box it is learned. Practice does not change the level.

The boxes follow the Leitner system as described by Settles and Meeder (2016). The waits and the
return to the first box are our own choice.

## Sources

The lessons quote and paraphrase the official documentation of each language:

- C#: [Microsoft Learn](https://learn.microsoft.com/en-us/dotnet/csharp/) (CC BY 4.0)
- Python: [Python documentation](https://docs.python.org/3/) (Copyright © 2001 Python Software Foundation,
  PSF License Version 2)
- JavaScript: [MDN Web Docs](https://developer.mozilla.org/en-US/docs/Web/JavaScript) by Mozilla
  Contributors (CC BY-SA 2.5), so the texts of the JavaScript lessons are available under the same licence

Every lesson shows its source, and the Sources page in the app lists all of them,
including the design inspiration. The fonts are [Onest](https://github.com/simpals/onest) and
[JetBrains Mono](https://github.com/JetBrains/JetBrainsMono), both under the SIL Open Font License.

PELÁNEK, Radek. Applications of the Elo rating system in adaptive educational systems.
*Computers & Education*. 2016. DOI 10.1016/j.compedu.2016.03.017.

SETTLES, Burr and MEEDER, Brendan. A Trainable Spaced Repetition Model for Language Learning.
*Proceedings of the 54th Annual Meeting of the Association for Computational Linguistics*. 2016.
DOI 10.18653/v1/P16-1174.
