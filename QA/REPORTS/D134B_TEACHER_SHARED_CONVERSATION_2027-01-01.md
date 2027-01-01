# Teacher class, roster and attendance conversation

AcademyDesk connects upcoming assigned classes, the selected class roster and one
attendance mark in the existing Teacher composer. The private Mini intent
contract proposes a read or attendance intake from the current message. AcademyDesk
keeps class and learner selections in the current signed-in conversation, scopes
each operation to current authority and independently validates the result.

The class read covers the existing 31-day schedule window. Read and choose a
class by its scheduled time, then ask for its roster. Learner codes distinguish
equal names, with the scoped record reference available when a code cannot
distinguish the records. Asking about an unspecified learner after viewing a
roster prompts for a selection. Attendance still requires the explicit review and
confirmation controls. An uncertain confirmation is recovered with a GET for the
same request. The Manual Teacher portal is available during provider downtime.

The workspace stays behind the existing Testing-only policy and the separate
Teacher workspace and attendance flags. Selections live in the current tab and
clear on login changes or reload. The existing protected attendance receipt can
be recovered following reload.

| Check | Result |
| --- | --- |
| API and harness builds | Passed, zero warnings or errors |
| API regressions | 3,042 passed, zero failures or skips |
| Disposable SQL regression | 40 existing attendance and 25 Teacher read checks passed in run `bf6d1973ecb749188d68c0eb2593efeb` |
| Affected client contracts | 24 passed |
| Web build and generated TypeScript | Passed |
| Full web lint | 192 files, 0 errors and 60 existing warnings |
| Focused Core tests | 859 passed in the cached Linux image |
| Actual local 4B browser and SQL | 8 browser and 11 native checks passed. All 8 original model completions independently validated. |

The first Windows Core test launch hit the missing POSIX locking module.
The cached Linux run used the source and schemas directly. An initial concurrent
web run stopped on the 3 GiB memory admission check after export. A sequential
rerun passed the build, export and TypeScript checks under the same guard.

The live packet `3f35ff022cc7459c99f285bb3c134598` used SQL run
`82172cafdb5e4ae9a9303fc35e8c711c`. The browser used the actual API and Identity
session. The lost-reply check discarded the response after the real save, then
recovered the receipt by GET. SQL verified exactly one scoped attendance mark,
one in-app notice and one save audit. Invoice and payment amounts stayed intact.
The original seven stopped containers were preserved and the run cleaned up its
own resources. The walkthrough was verified at a mobile viewport in both themes.

PentaMini source is [`ecf326e`](https://github.com/AcademyDesk/PentaMini/commit/ecf326ebecf7098119217379390fd876c2006149).
The new intent and the unchanged attendance extractors were verified against the
original local completions. Private synthetic evidence stays under `.build-check`.
The [prior foundation CI](https://github.com/AcademyDesk/AcademyDesk/actions/runs/53093494537)
passed the ordinary job. The paired scripted onboarding job failed before it
could access its pinned Core source. This combined branch needs its own hosted
verification run.

The bounded test evidence covers the selected Teacher workflow. Wider Teacher
and Platform workflows, independent outcome qualification, physical devices,
restore, staging and critical issue verification remain in the release checklist.
The existing paired hosted job is blocked on private PentaMini source access
through `PENTA_SOURCE_READ_TOKEN`. Production model qualification and the 90%
eligible outcomes measurement remain open.
