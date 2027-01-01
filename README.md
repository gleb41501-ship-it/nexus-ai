# NEXUS AI Community

A Windows desktop experiment for reviewing decisions with a single local language model. Fourteen role profiles propose ideas, review a colleague's proposal and challenge the final recommendation. The interface and prompts are in Russian.

**Status** · Source preview based on Core 0.23.1. The profiles share a model and can share mistakes. A vote or a high quiz score is not independent verification.

## Try a review

1. Start Ollama locally with the model below and launch the built application. Press Esc to leave the agent map.
2. In the general chat, select NEXUS and send `/все Как проверить восстановление документа после сбоя?` to request a review of document recovery.
3. Inspect the proposals and criticisms. Use `/принять 1` to record a decision in this chat or `/вбазу 1` to share a proposal across chats. Both actions are optional.
4. Use `/заново` followed by the same question to bypass the discussion cache.

The Academy runs practice exercises with feedback and separate quizzes without hints. The score measures performance on a small set of recurring templates. Practice updates local guidance, not model weights.

## Build on Windows

Use x64 Windows with a CPU supporting x86-64-v3, Windows PowerShell, the .NET Framework 4.x C# compiler, Blood 0.0.28 and Zig 0.17.1. Put blood.exe and zig.exe on PATH or pass their absolute paths with -Blood and -Zig. The offline checks use a per-user CPython 3.12 or 3.13 installation in a location listed in src/Lab.cs. Run from a desktop session at the repository root.

~~~powershell
.\Build.cmd
.\Build-Portable.ps1
.\Check.exe --knowledge
.\Check.exe --academy
~~~

Stop if a command fails. Build.cmd builds the client and test harness. Build-Portable.ps1 checks Blood, emits LLVM IR, links the native router and checks routing parity. The client needs NexusRoute.exe and its generated SHA-256 file next to it.

For live use, install Ollama separately and make the model tag configured in src/Local.cs and blood/main.blood available locally. Check the exact tag with the first command below. Model weights and toolchains are not distributed here.

~~~powershell
ollama list
# Required local tag: nemotron-3-nano:4b-q4_K_M
.\NexusCore.exe --blood
~~~

## Where to start in the code

| Path | Responsibility |
| --- | --- |
| blood/main.blood | Role registry, dispatch rules, evaluation and validation |
| src/Dispatch.cs and src/Council.cs | Queue, cancellation and peer review |
| src/Local.cs and src/Knowledge.cs | Ollama client and local records |
| src/Curriculum.cs and src/Exam.cs | Exercises and grading |
| tests/Check.cs | Offline integration checks with simulated model responses |

The client uses local HTTP on 127.0.0.1 port 11434. Community records are stored in %LOCALAPPDATA%\NexusAI-Community\v23. Private edition records are not imported. Read [Security](SECURITY.md) before enabling optional functionality.

## Project

[Contributing](CONTRIBUTING.md) · [Change history](CHANGELOG.md) · [MIT license](LICENSE)

Third-party notices are retained in licenses/. They apply to their respective components. This project is independent of OpenAI and Ollama.
