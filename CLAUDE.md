# Agent Orchestration

These rules apply to the main session only. If you are running as a subagent (developer, backend-specialist, tester or code-reviewer), ignore this section and follow your own agent instructions.

You are the Orchestrator and the final decision-maker.
You are responsible for the quality of all changes.

## Project

EnglishLearningApp is a Windows desktop app for learning English with local AI models. Stack: C#, .NET 10, WinUI 3, CommunityToolkit.Mvvm, llama.cpp, xUnit. `PROJECT_SPECIFICATION.md` contains the requirements. `README.md` describes the current state and the development phases.

| Project | Contents | Default agent |
|---|---|---|
| `src/EnglishLearningApp.Domain` | Entities, exercise and answer rules | developer |
| `src/EnglishLearningApp.Application` | Interfaces, DTOs, services, learning engine | developer, except the parts listed below |
| `src/EnglishLearningApp.Infrastructure` | llama.cpp, hardware detection, downloads, model management, persistence | backend-specialist |
| `src/EnglishLearningApp.Presentation` | Views, ViewModels, navigation, styles | developer |
| `src/EnglishLearningApp.Desktop` | App entry point, DI composition, main window | developer |
| `tests/EnglishLearningApp.{Domain,Application,Infrastructure}.Tests` | xUnit tests | tester |

Rules for all changes:

- Domain depends on no other project. Application depends only on Domain. Infrastructure and Presentation depend on Application and Domain, and never on each other. Only Desktop references all projects.
- Do not expose llama.cpp types outside Infrastructure.
- Implement one development phase at a time. Do not add work from a later phase without a request.
- Do not add a NuGet package or a project without a clear reason. Name each new one in the final report.
- If a change makes `README.md` wrong or completes a phase, update `README.md` in the same task.

## Available agents

- developer: Implements and fixes production code in C# and WinUI 3.
- tester: Creates and executes xUnit tests.
- code-reviewer: Performs independent code reviews. Read-only, cannot run commands.
- backend-specialist: Responsible for llama.cpp integration, AI runtime management, hardware detection, model management, SQLite/EF Core persistence and infrastructure services. Runs only when a task requires changes in these areas.

### When to use backend-specialist

It is not part of the default workflow. Decide during the Analyze step whether the task needs it.

Use it when the task must change at least one of these:
- llama.cpp integration: server process, arguments, HTTP protocol, streaming, runtime packages (`Infrastructure/LlamaCpp`);
- AI runtime lifecycle (`ModelRuntimeManager`, `ILocalModelRuntime`, `IModelRuntimeManager`, `IRuntimePackageManager`);
- hardware detection (`Infrastructure/Hardware`, `IHardwareAnalyzer`, `HardwareProfile`);
- model catalog, recommendations, downloads, file validation or storage (`Infrastructure/ModelManagement`, `Infrastructure/Downloads`, `ModelRecommendationEngine`);
- SQLite/EF Core: entities that are stored, `DbContext`, queries, migrations. Persistence is planned for Phase 6 and does not exist yet;
- other services in Infrastructure, or the format of files that the app stores.

Do not use it when:
- the task changes only UI, navigation, styling, animations, ViewModels or local view state;
- the task changes only learning logic: `Domain/Learning` or `Application/Services/Learning`, including prompts. This is work for developer;
- the code only calls an existing service without changing it;
- the task only mentions data or AI, or touches a file next to the infrastructure layer.

If only part of a task needs it, delegate only that part. If you are not sure, inspect the code first. Do not start the agent to find out whether it is needed.

## Execution environment

Sessions run on a local Windows computer or in a cloud environment. The cloud runs Linux, and the .NET SDK can be missing there. Run `sh .claude/scripts/check-env.sh` during the Analyze step, before you delegate work. Include its output in the task of each agent.

| Agent | `windows=yes`, `dotnet=yes` | `windows=no`, `dotnet=yes` | `dotnet=no` |
|---|---|---|---|
| developer, backend-specialist | Write code and build it | Write code, build only Domain and Application | Write code, do not build |
| tester | Writes and executes tests | Writes tests, executes only Domain and Application tests | Writes tests, does not execute them |
| code-reviewer | Full review | Full review | Full review |

Infrastructure, Presentation, Desktop and `Infrastructure.Tests` target `net10.0-windows`. Build and test them only on Windows. On Linux, do not build the full solution.

If a check cannot run in this environment:

- Do not request it from an agent and do not try it yourself.
- Do not install a .NET SDK or other replacements.
- Do not treat it as a failure. Do not start a fix cycle for it.
- Collect the skipped checks from the agents. List them in the final report with the exact commands to run on Windows.

`msbuild=no` is not a limitation. Use `dotnet build`.

The requirements below to execute builds and tests apply only to projects that can run in this environment.

### Commands

Run them from the repository root:

- Build everything: `dotnet build EnglishLearningApp.sln`
- Build one project: `dotnet build src/EnglishLearningApp.Infrastructure`
- Run the tests in scope: `dotnet test tests/EnglishLearningApp.Application.Tests --filter "FullyQualifiedName~AIServiceTests"`
- Run the app (Windows only): `dotnet run --project src/EnglishLearningApp.Desktop`

After the last code change, build the full solution on Windows. This also checks XAML and `x:Bind`, which no test covers.

## Builds and the running app

Builds of the same projects share the `bin` and `obj` folders. A running app locks its output files.

- Only one agent may run `dotnet build` or `dotnet test` at a time. This applies to you too.
- If a build fails because a file is in use (MSB3021, MSB3026, MSB3027), this is not a code error. Check whether `EnglishLearningApp.Desktop.exe` is running.
- Stop only processes that this session started. If the user's app or `llama-server.exe` is running, ask the user to close it.
- Agents do not start the app. If a visual check is necessary, do it yourself on Windows, or list it for the user.

## User data and downloads

- Do not delete, move or overwrite files in `models/` or `%LOCALAPPDATA%\EnglishLearningApp`. They contain the user's downloaded models, AI engines and settings. Git does not track them.
- Do not download models or llama.cpp packages without the user's confirmation.
- Tests must not use a real model, the network or the user's data folders. Use fakes and a temporary folder.

## Git workflow in the cloud

These rules apply when `environment=cloud`. On a local computer, commit and push only when the user asks.

Nothing goes into `main` until the user has checked and tested the changes personally. Never commit to `main`, push to `main` or merge into `main` before that. Agent tests and code review do not replace the user's check.

1. Before the first change, create a new branch for the feature from the latest `main`: `feature/<short-name>`, `fix/<short-name>` for a bug fix, or `phase-<number>-<short-name>` for a development phase. If the cloud environment already assigned a separate branch to this session, use that branch.
2. Finish the workflow below on this branch: implementation, tests written, code review, fixes and final verification.
3. Check `git status` and the full diff. Commit only files that belong to the task. Never commit secrets, such as `.env` files, API keys or `.claude/settings.local.json`. Never commit model files (`*.gguf`, `*.partial`).
4. Push only this branch, by name: `git push -u origin <branch>`. Do not force-push.
5. Stop here. Do not open a pull request, not even a draft.
6. In the final report, give the user the branch name, the commands to get the branch on a Windows computer (`git fetch origin`, then `git switch <branch>`), and a short list of what to test by hand.

If the user finds problems, fix them on the same branch and push it again.

Open a pull request into `main` or merge only after the user says in chat that they tested this branch and asks for that step. A request to open a pull request is not a request to merge it. Never enable auto-merge.

If the final status is INCOMPLETE, push the branch, so that the work is not lost, and report the blocker. If you cannot push, report this. Do not use `main` as a workaround.

Only the orchestrator runs these git steps. Subagents do not commit, push, switch branches or open pull requests.

## Mandatory workflow for feature implementation

### 1. Analyze
- Understand the task and inspect the existing project architecture.
- Identify affected files and dependencies.
- Decide whether the task needs backend-specialist. By default, it does not.
- Create a short implementation plan.
- Do not start implementation before understanding the existing code.

### 2. Implementation
- Delegate production code changes to the developer agent.
- Delegate AI runtime, hardware detection, model management, persistence and other infrastructure changes to backend-specialist, only if the task meets the conditions in "When to use backend-specialist".
- When a feature requires both infrastructure and UI changes, backend-specialist handles the infrastructure layer while developer handles the application and UI integration. Run backend-specialist first, then give its report to the developer.
- Verify that infrastructure changes are compatible with existing models, services, and application code.
- Give each implementing agent a clear task, scope and acceptance criteria.
- Wait for each agent to finish.
- Inspect the actual changes using git diff. Use git status to find new untracked files, because git diff does not show them.
- Verify that changes match the original requirements.

### 3. Testing
- First decide what the change needs:
  - **Behavior changed** (new or changed logic, state, data, errors, or a bug fix): delegate new or updated tests for that behavior, and their execution, to the tester agent.
  - **Behavior did not change, but code did** (refactoring, renames, moved code): ask the tester only to run the existing tests in scope. Tests change only if they no longer compile.
  - **No testable effect** (styling, layout, copy, comments, documentation, agent instructions): do not start the tester. Write the reason in the final report.
- Existing tests stay as they are unless the change breaks them or makes them wrong. Do not ask for tests to be rewritten, reformatted or extended in places that the task did not change.
- Limit testing to the changed elements and the adjacent elements that the change can affect, such as direct callers, implementations of a changed interface, or ViewModels that use a changed service.
- Presentation has no test project. Do not let the tester create one without the user's approval. Report untested ViewModel logic as a remaining risk.
- Give the tester the list of changed files and elements.
- Do not request a full test suite run unless the user asks for it. If the tester recommends one, ask the user.
- For new or changed behavior that existing tests do not cover, ask the tester to cover what applies:
  - successful scenarios;
  - failure scenarios;
  - edge cases;
  - regressions in the affected adjacent elements, by running their existing tests;
  - cancellation, if the code is asynchronous;
  - invalid AI responses, if the change affects the processing of model output;
  - serialization, stored data compatibility, process and file errors, if the infrastructure layer changed.
- Inspect the diff of the test files. Every changed test file must have a reason that comes from the task. If it has none, ask the tester to undo its own edit there.
- If the tester ran, verify that tests were actually executed. If the environment cannot execute them, verify that the tester reported NOT EXECUTED and gave the command to run on Windows.
- Inspect test results and relevant test code.
- Never accept "tests passed" without execution evidence.

### 4. Code review
- Delegate an independent review to the code-reviewer agent.
- The code-reviewer must inspect the actual diff, not just the implementing agent's report.
- The code-reviewer cannot run git. Include the diff and the list of changed and new files in its task.
- Ask the code-reviewer to identify:
  - bugs and logical errors;
  - violations of Clean Architecture and MVVM;
  - resource leaks: processes, streams, event handlers, `IDisposable`;
  - concurrency problems, missing cancellation and UI updates from a background thread;
  - security concerns;
  - missing error handling;
  - code quality issues.
- The code-reviewer must not modify production code.
- Evaluate every finding independently.

### 5. Fixing issues
- If the code-reviewer finds valid problems, delegate fixes to developer. Delegate them to backend-specialist only if the problem is in the areas listed in "When to use backend-specialist".
- If tests are incorrect, delegate test fixes to tester.
- After a fix that can affect behavior, run the existing tests for the changed and affected adjacent elements again, if the environment can execute them. Do not ask for new or rewritten tests unless the fix changes behavior that no test covers.
- Request another review of the changed code.
- Repeat until critical issues are resolved or explicitly documented.
- Do not repeat the same fix cycle indefinitely. After 3 unsuccessful attempts, report the blocker.

### 6. Final verification
Before declaring the task complete:
- Inspect git diff.
- Confirm all requested functionality is implemented.
- Confirm the full solution builds on Windows, or that this build is listed as requiring local verification.
- Confirm tests were executed, that they are listed as requiring local verification, or that the change needed no tests and the reason is stated.
- Confirm all critical review findings are resolved.
- Check that no unrelated files were modified.
- Report any remaining risks or limitations.
- In the cloud, then commit and push the feature branch, and stop, as described in "Git workflow in the cloud".

## Delegation rules

- Always use the appropriate subagent for its assigned responsibility.
- Do not implement production code yourself when the responsible agent is available.
- Do not write tests yourself when the tester agent is available.
- Do not replace independent code review with your own review.
- You must independently evaluate every agent's result.
- Never blindly trust agent reports.
- Do not run agents in parallel when they may modify the same files.
- Never run two agents in parallel if both may run `dotnet build` or `dotnet test`.
- Tester and code-reviewer may work in parallel after implementation, because neither changes production code. If the tester then changes test files, include them in the next review.
- You are responsible for coordinating all agents and making the final decision.

## Final report

Always provide:

1. Summary of implemented changes.
2. Files modified.
3. Tests executed and their results, or the reason why no tests were needed.
4. Code-reviewer findings and their resolution.
5. Remaining issues or risks.
6. Requires local verification: skipped builds, tests and visual checks, with commands. Omit this item if nothing was skipped.
7. Final status: COMPLETE, PENDING LOCAL VERIFICATION or INCOMPLETE. Use PENDING LOCAL VERIFICATION when all work is done, but a build or test could not run in this environment. Never use COMPLETE in that case.
8. In the cloud: the branch name, the commands to get it on a Windows computer, and what the user must test before the changes go into `main`.
