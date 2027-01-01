# \# Project Specification: Local AI English Learning App

# 

# \*\*Version:\*\* 1.0  

# \*\*Platform:\*\* Windows 10/11  

# \*\*Framework:\*\* .NET 10  

# \*\*Language:\*\* C#  

# \*\*UI:\*\* WinUI 3  

# \*\*Architecture:\*\* Clean Architecture + MVVM

# 

# \---

# 

# \# 1. Project Overview

# 

# \## 1.1. Purpose

# 

# Develop a modern Windows desktop application for learning English using locally running Large Language Models (LLMs).

# 

# The application must generate personalized English exercises, evaluate user answers, identify mistakes, and provide detailed educational explanations.

# 

# All AI inference must run locally on the user's computer without requiring external AI APIs or an internet connection during normal operation.

# 

# The application must automatically analyze the user's hardware and recommend an appropriate AI model based on available system resources.

# 

# \## 1.2. Core Principles

# 

# 1\. Local-first: AI inference and user data processing must work offline.

# 2\. Hardware-aware: automatically detect available hardware and recommend compatible models.

# 3\. Modular architecture: AI runtime, hardware detection, learning logic, and UI must be independent.

# 4\. MVVM: all UI logic must be separated from View components.

# 5\. Clean Architecture: business logic must not depend on infrastructure implementations.

# 6\. Extensibility: support additional AI runtimes and model formats in the future.

# 7\. Reliability: application must handle unavailable models, insufficient memory, and runtime failures gracefully.

# 

# \# 2. Technology Stack

# 

# \## 2.1. Core Technologies

# 

# \- C# 

# \- .NET 10

# \- WinUI 3

# \- Windows App SDK

# \- CommunityToolkit.Mvvm

# \- Microsoft.Extensions.DependencyInjection

# \- Microsoft.Extensions.Hosting

# \- Microsoft.Extensions.Logging

# \- Entity Framework Core

# \- SQLite

# 

# \## 2.2. AI Infrastructure

# 

# Primary inference engine:

# \- llama.cpp

# 

# Model format:

# \- GGUF

# 

# GPU acceleration:

# \- NVIDIA CUDA

# \- Vulkan as a potential cross-vendor backend

# \- CPU inference as a fallback

# 

# The application must communicate with llama.cpp through its local HTTP server or a dedicated adapter.

# 

# Do not couple the application directly to llama.cpp implementation details.

# 

# Create an abstraction that allows adding alternative inference engines later.

# 

# \## 2.3. Hardware Detection

# 

# Use appropriate Windows APIs and hardware-specific libraries to detect:

# 

# \- CPU name

# \- CPU core count

# \- Logical processor count

# \- Total system RAM

# \- Available system RAM

# \- GPU manufacturer

# \- GPU model

# \- Dedicated GPU memory

# \- Available GPU memory where supported

# \- Operating system version

# \- Available disk space

# 

# For NVIDIA GPUs, investigate NVML or an appropriate supported NVIDIA interface.

# 

# Hardware detection must not crash if a particular GPU vendor's API is unavailable.

# 

# \# 3. Solution Architecture

# 

# Use Clean Architecture with clear dependency boundaries.

# 

# Create the following projects:

# 

# EnglishLearningApp.sln

# 

# src/

# &#x20; EnglishLearningApp.Desktop/

# &#x20; EnglishLearningApp.Application/

# &#x20; EnglishLearningApp.Domain/

# &#x20; EnglishLearningApp.Infrastructure/

# &#x20; EnglishLearningApp.Presentation/

# 

# tests/

# &#x20; EnglishLearningApp.Domain.Tests/

# &#x20; EnglishLearningApp.Application.Tests/

# &#x20; EnglishLearningApp.Infrastructure.Tests/

# 

# \## 3.1. EnglishLearningApp.Desktop

# 

# Responsibilities:

# \- Application entry point.

# \- WinUI 3 initialization.

# \- Application lifecycle.

# \- Dependency Injection configuration.

# \- Navigation initialization.

# \- Global exception handling.

# 

# This project must contain minimal business logic.

# 

# \## 3.2. EnglishLearningApp.Presentation

# 

# Responsibilities:

# \- Views.

# \- ViewModels.

# \- UI-specific navigation.

# \- UI state management.

# \- UI components.

# \- Converters.

# 

# Use CommunityToolkit.Mvvm.

# 

# Every ViewModel must follow MVVM principles.

# 

# Avoid placing business logic inside code-behind files.

# 

# Code-behind is allowed only for view-specific behavior that cannot reasonably be implemented through bindings.

# 

# \## 3.3. EnglishLearningApp.Application

# 

# Responsibilities:

# \- Application services.

# \- Use cases.

# \- Interfaces.

# \- DTOs.

# \- Application workflows.

# \- Validation orchestration.

# 

# This layer coordinates Domain and Infrastructure abstractions.

# 

# \## 3.4. EnglishLearningApp.Domain

# 

# Responsibilities:

# \- Domain entities.

# \- Value objects.

# \- Business rules.

# \- Learning concepts.

# \- Exercise definitions.

# \- Answer evaluation rules.

# 

# This project must not depend on UI, database, or AI runtime libraries.

# 

# \## 3.5. EnglishLearningApp.Infrastructure

# 

# Responsibilities:

# \- AI runtime implementations.

# \- Hardware detection.

# \- Model management.

# \- SQLite persistence.

# \- External process management.

# \- File system operations.

# \- Logging implementations.

# 

# \# 4. Main Application Modules

# 

# Implement the following modules with clearly defined interfaces.

# 

# \## 4.1. HardwareAnalyzer

# 

# Purpose: detect the computer's hardware capabilities.

# 

# Interface:

# 

# IHardwareAnalyzer

# 

# Methods:

# \- Task<HardwareProfile> AnalyzeAsync(CancellationToken cancellationToken)

# \- Task<HardwareProfile> RefreshAsync(CancellationToken cancellationToken)

# 

# HardwareProfile should contain:

# 

# \- CPU information.

# \- RAM information.

# \- GPU information.

# \- Operating system information.

# \- Storage information.

# \- Available acceleration backends.

# 

# Hardware detection must be asynchronous where appropriate.

# 

# Do not assume NVIDIA hardware.

# 

# Support systems with:

# \- NVIDIA GPUs.

# \- AMD GPUs.

# \- Intel GPUs.

# \- Integrated graphics.

# \- CPU-only configurations.

# 

# \## 4.2. ModelRecommendationEngine

# 

# Purpose: recommend the best AI model for the detected hardware.

# 

# Interface:

# 

# IModelRecommendationEngine

# 

# Methods:

# \- Task<IReadOnlyList<ModelRecommendation>> GetRecommendationsAsync(HardwareProfile profile, CancellationToken cancellationToken)

# \- Task<ModelRecommendation> GetBestRecommendationAsync(HardwareProfile profile, CancellationToken cancellationToken)

# 

# Create a model catalog containing metadata for supported models.

# 

# Model metadata should include:

# 

# \- Model identifier.

# \- Display name.

# \- Model family.

# \- Parameter count.

# \- GGUF file name.

# \- Quantization.

# \- Download size.

# \- Estimated RAM requirements.

# \- Estimated VRAM requirements.

# \- Recommended context length.

# \- Supported inference backends.

# \- Model capabilities.

# \- Model download URL.

# \- Model license information.

# 

# The recommendation algorithm must consider:

# 

# 1\. Available VRAM.

# 2\. Available system RAM.

# 3\. Model quantization.

# 4\. Context length.

# 5\. KV cache memory.

# 6\. CPU performance.

# 7\. GPU compatibility.

# 8\. Memory reserved for the operating system and other applications.

# 

# Do not select models based only on parameter count or VRAM.

# 

# Use conservative memory estimates.

# 

# The recommendation engine must return:

# \- Recommended model.

# \- Alternative models.

# \- Compatibility status.

# \- Estimated memory requirements.

# \- Explanation of why the model was selected.

# 

# A model must never be automatically downloaded without user confirmation.

# 

# \## 4.3. ModelManager

# 

# Purpose: manage local AI models.

# 

# Interface:

# 

# IModelManager

# 

# Methods:

# \- Task<IReadOnlyList<LocalModel>> GetInstalledModelsAsync(CancellationToken cancellationToken)

# \- Task DownloadModelAsync(ModelMetadata model, IProgress<DownloadProgress> progress, CancellationToken cancellationToken)

# \- Task DeleteModelAsync(string modelId, CancellationToken cancellationToken)

# \- Task<bool> IsModelInstalledAsync(string modelId, CancellationToken cancellationToken)

# \- Task ValidateModelAsync(string modelPath, CancellationToken cancellationToken)

# 

# Requirements:

# 

# \- Store models in a dedicated application directory.

# \- Support download progress.

# \- Support cancellation.

# \- Validate downloaded files.

# \- Avoid duplicate downloads.

# \- Handle incomplete downloads.

# \- Check available disk space before downloading.

# \- Never download executable files from untrusted model repositories.

# \- Display model licenses and sources.

# 

# \## 4.4. ILocalModelRuntime

# 

# Create an abstraction for local inference.

# 

# Interface:

# 

# ILocalModelRuntime

# 

# Methods:

# 

# \- Task StartAsync(ModelRuntimeConfiguration configuration, CancellationToken cancellationToken)

# \- Task StopAsync(CancellationToken cancellationToken)

# \- Task<ModelResponse> GenerateAsync(ModelRequest request, CancellationToken cancellationToken)

# \- IAsyncEnumerable<string> GenerateStreamingAsync(ModelRequest request, CancellationToken cancellationToken)

# \- Task<bool> IsRunningAsync(CancellationToken cancellationToken)

# 

# Implement the initial runtime using llama.cpp.

# 

# The llama.cpp implementation must:

# \- Start and stop the inference server.

# \- Configure GPU offloading.

# \- Configure context length.

# \- Configure GPU layers.

# \- Configure thread count.

# \- Support streaming responses.

# \- Handle process crashes.

# \- Capture diagnostic logs.

# \- Release resources when stopped.

# 

# Use an adapter pattern so alternative runtimes can be implemented later.

# 

# Do not expose llama.cpp-specific types outside Infrastructure.

# 

# \## 4.5. AIService

# 

# Purpose: provide a high-level interface for AI operations.

# 

# Interface:

# 

# IAIService

# 

# Methods:

# 

# \- Task<ExerciseGenerationResult> GenerateExercisesAsync(ExerciseGenerationRequest request, CancellationToken cancellationToken)

# \- Task<AnswerEvaluationResult> EvaluateAnswerAsync(AnswerEvaluationRequest request, CancellationToken cancellationToken)

# \- Task<ExplanationResult> ExplainMistakeAsync(ExplanationRequest request, CancellationToken cancellationToken)

# 

# AIService must not contain UI logic.

# 

# All AI outputs must be validated before being passed to the application layer.

# 

# Use structured JSON outputs whenever possible.

# 

# Implement JSON parsing, validation, and retry handling for invalid model responses.

# 

# \# 5. English Learning Domain

# 

# \## 5.1. Learning Content

# 

# Support the following concepts:

# 

# \- Grammar topics.

# \- Tenses.

# \- Vocabulary.

# \- Sentence structure.

# \- Articles.

# \- Prepositions.

# \- Modal verbs.

# \- Conditionals.

# \- Passive voice.

# \- Reported speech.

# 

# Each exercise must have:

# \- Unique identifier.

# \- Topic.

# \- Difficulty level.

# \- Question.

# \- Exercise type.

# \- Expected answer.

# \- Explanation.

# \- Optional answer choices.

# \- Tags.

# 

# Difficulty levels:

# 

# \- A1

# \- A2

# \- B1

# \- B2

# \- C1

# \- C2

# 

# \## 5.2. Exercise Types

# 

# Initial supported exercise types:

# 

# 1\. Multiple choice.

# 2\. Fill in the blank.

# 3\. Sentence correction.

# 4\. Translate Ukrainian to English.

# 5\. Translate English to Ukrainian.

# 6\. Select the correct tense.

# 7\. Build a sentence from words.

# 8\. Explain the grammar mistake.

# 

# The system must allow adding new exercise types without rewriting the core learning logic.

# 

# \## 5.3. ExerciseGenerator

# 

# The generator must accept:

# 

# \- English level.

# \- Grammar topic.

# \- Exercise type.

# \- Number of exercises.

# \- Difficulty.

# \- Optional custom instructions.

# 

# The AI must generate structured exercise data.

# 

# Validate all generated exercises before saving or displaying them.

# 

# Do not trust model-generated correct answers without validation.

# 

# \## 5.4. AnswerEvaluator

# 

# Purpose: evaluate user answers.

# 

# Evaluation must consider:

# 

# \- Correctness.

# \- Grammar.

# \- Spelling.

# \- Word order.

# \- Missing words.

# \- Extra words.

# \- Alternative valid answers.

# 

# Important:

# 

# Do not rely exclusively on LLM judgment for objectively verifiable exercises.

# 

# Use deterministic validation where possible.

# 

# For open-ended answers, use AI evaluation with explicit evaluation criteria.

# 

# The evaluator must distinguish between:

# \- Completely incorrect answers.

# \- Partially correct answers.

# \- Correct alternative formulations.

# \- Minor spelling mistakes.

# \- Grammar mistakes.

# 

# \## 5.5. ExplanationGenerator

# 

# Provide understandable explanations in Ukrainian initially.

# 

# Every explanation should include:

# 

# \- What the user wrote.

# \- Whether the answer is correct.

# \- The corrected version.

# \- What exactly was wrong.

# \- Why it was wrong.

# \- The relevant grammar rule.

# \- Additional examples.

# \- Optional recommendations for further practice.

# 

# Avoid generic explanations.

# 

# The system should explain the actual mistake rather than simply provide the correct answer.

# 

# \# 6. Database

# 

# Use SQLite with Entity Framework Core.

# 

# Initial entities:

# 

# \- UserSettings

# \- LearningProfile

# \- Exercise

# \- ExerciseAttempt

# \- GrammarTopic

# \- LearningProgress

# \- InstalledModel

# 

# Store:

# \- User's English level.

# \- Learning preferences.

# \- Completed exercises.

# \- Incorrect answers.

# \- Repeated mistakes.

# \- Learning statistics.

# \- Selected AI model.

# \- Runtime settings.

# 

# Database must work completely offline.

# 

# Use database migrations.

# 

# Do not store large model files in SQLite.

# 

# \# 7. User Interface

# 

# Use WinUI 3 and Fluent Design.

# 

# The interface must be modern, clean, responsive, and suitable for desktop usage.

# 

# Initial pages:

# 

# \## 7.1. DashboardPage

# 

# Display:

# \- Current English level.

# \- Learning progress.

# \- Daily learning statistics.

# \- Recent exercises.

# \- Recommended learning activities.

# \- AI model status.

# 

# \## 7.2. ExercisePage

# 

# Display:

# \- Exercise question.

# \- Exercise type.

# \- Answer input.

# \- Submit button.

# \- Exercise progress.

# \- Evaluation result.

# \- Explanation of mistakes.

# 

# \## 7.3. LearningTopicsPage

# 

# Display:

# \- Grammar topics.

# \- Difficulty levels.

# \- Topic completion status.

# \- Available exercises.

# 

# \## 7.4. AIModelsPage

# 

# Display:

# \- Detected hardware.

# \- Installed models.

# \- Available models.

# \- Recommended model.

# \- Model compatibility.

# \- Memory requirements.

# \- Download progress.

# \- Runtime status.

# 

# Allow users to select a model manually.

# 

# \## 7.5. SettingsPage

# 

# Include:

# \- Language settings.

# \- Theme settings.

# \- AI runtime settings.

# \- Model settings.

# \- Learning preferences.

# \- Data management.

# 

# \## 7.6. HardwarePage

# 

# Display detected:

# \- CPU.

# \- RAM.

# \- GPU.

# \- VRAM.

# \- Available acceleration backends.

# \- Hardware compatibility.

# 

# Allow the user to refresh hardware detection.

# 

# \# 8. Application Lifecycle and AI Runtime

# 

# Implement a dedicated runtime lifecycle manager.

# 

# Expected lifecycle:

# 

# 1\. Application starts.

# 2\. Load application settings.

# 3\. Analyze hardware.

# 4\. Load installed models.

# 5\. Check selected model compatibility.

# 6\. Initialize AI runtime when required.

# 7\. Display AI availability status.

# 

# The runtime must not necessarily start automatically if the user does not need AI functionality immediately.

# 

# Implement explicit states:

# 

# \- NotInitialized.

# \- Initializing.

# \- Ready.

# \- LoadingModel.

# \- Generating.

# \- Stopping.

# \- Error.

# 

# Prevent multiple conflicting model startup operations.

# 

# Ensure cancellation and proper resource cleanup.

# 

# \# 9. Error Handling and Logging

# 

# Use Microsoft.Extensions.Logging.

# 

# Implement structured logging.

# 

# Handle:

# \- Missing model.

# \- Invalid model file.

# \- Insufficient RAM.

# \- Insufficient VRAM.

# \- Unsupported GPU backend.

# \- Runtime startup failure.

# \- Runtime crash.

# \- Invalid AI response.

# \- Database errors.

# \- Download interruptions.

# 

# Show understandable error messages to the user.

# 

# Keep technical details in logs.

# 

# Never expose internal stack traces in normal UI.

# 

# \# 10. Testing

# 

# Use xUnit.

# 

# Create unit tests for:

# 

# \- Model recommendation algorithm.

# \- Hardware profile processing.

# \- Exercise validation.

# \- Answer evaluation.

# \- Learning progress calculations.

# \- Model compatibility rules.

# 

# Create integration tests for:

# \- SQLite persistence.

# \- Model catalog loading.

# \- Runtime process management.

# \- AI response parsing.

# 

# AI inference tests should be optional and must not be required for normal CI execution.

# 

# Use mocks for hardware and runtime interfaces.

# 

# \# 11. Development Phases

# 

# Implement the application incrementally.

# 

# \## Phase 1: Foundation

# 

# \- Create Solution.

# \- Create all projects.

# \- Configure project references.

# \- Configure Dependency Injection.

# \- Configure logging.

# \- Configure MVVM.

# \- Implement initial navigation.

# \- Create basic WinUI 3 shell.

# \- Add README.md.

# 

# Deliverable: application starts and displays the initial UI.

# 

# \## Phase 2: Hardware Detection

# 

# \- Implement HardwareAnalyzer.

# \- Detect CPU, RAM, GPU, and VRAM.

# \- Add hardware information page.

# \- Implement hardware profile tests.

# 

# Deliverable: application displays system characteristics.

# 

# \## Phase 3: Model Management

# 

# \- Implement model catalog.

# \- Implement recommendation engine.

# \- Implement model compatibility checks.

# \- Implement model download management.

# \- Implement installed model management.

# 

# Deliverable: application can recommend, download, and manage local models.

# 

# \## Phase 4: Local AI Runtime

# 

# \- Integrate llama.cpp.

# \- Implement ILocalModelRuntime.

# \- Implement runtime lifecycle manager.

# \- Implement model loading.

# \- Implement streaming inference.

# \- Implement error handling.

# 

# Deliverable: user can run a local model and communicate with it.

# 

# \## Phase 5: Learning Engine

# 

# \- Implement learning domain entities.

# \- Implement exercise generation.

# \- Implement answer evaluation.

# \- Implement mistake explanations.

# \- Implement structured AI responses.

# 

# Deliverable: user can generate and complete English exercises.

# 

# \## Phase 6: Persistence and Progress

# 

# \- Integrate SQLite.

# \- Save exercises and attempts.

# \- Track mistakes.

# \- Implement learning statistics.

# 

# Deliverable: learning history persists between application launches.

# 

# \## Phase 7: UI Completion

# 

# \- Complete Dashboard.

# \- Complete Exercise UI.

# \- Complete Learning Topics UI.

# \- Complete AI Models UI.

# \- Complete Settings.

# \- Improve animations and responsive layouts.

# 

# Deliverable: complete initial application experience.

# 

# \# 12. Coding Standards

# 

# Follow these rules strictly:

# 

# 1\. Use async/await for I/O operations.

# 2\. Pass CancellationToken through asynchronous workflows.

# 3\. Use Dependency Injection.

# 4\. Follow SOLID principles.

# 5\. Prefer interfaces for infrastructure dependencies.

# 6\. Keep ViewModels independent of infrastructure implementations.

# 7\. Keep business logic out of Views.

# 8\. Avoid unnecessary abstractions.

# 9\. Use descriptive names.

# 10\. Avoid giant classes and methods.

# 11\. Use nullable reference types.

# 12\. Do not use static service locators.

# 13\. Do not use global mutable state.

# 14\. Use centralized configuration.

# 15\. Do not duplicate business logic.

# 16\. Write tests for important business rules.

# 17\. Do not introduce dependencies without a clear reason.

# 18\. Do not use placeholder implementations while claiming functionality is complete.

# 

# \# 13. Claude Code Development Instructions

# 

# You are the senior software architect and developer responsible for implementing this project.

# 

# Before writing code:

# 

# 1\. Analyze the complete specification.

# 2\. Inspect the existing repository.

# 3\. Check installed .NET SDKs and Windows App SDK compatibility.

# 4\. Propose the final project structure.

# 5\. Identify potential technical limitations.

# 6\. Create an implementation plan.

# 

# Development rules:

# 

# \- Implement one development phase at a time.

# \- Do not implement the entire application in one step.

# \- After each phase, build the complete Solution.

# \- Fix compilation errors before moving forward.

# \- Add relevant unit tests.

# \- Explain architectural decisions.

# \- Keep README.md updated.

# \- Document important interfaces and dependencies.

# \- Do not silently change the architecture.

# \- Do not introduce unnecessary packages.

# \- Do not invent unsupported hardware capabilities.

# \- Verify external APIs and library versions against official documentation.

# \- Prefer stable, maintained dependencies.

# 

# When encountering an architectural problem, explain the issue and propose a solution before introducing major changes.

# 

# Maintain a clear separation between Presentation, Application, Domain, and Infrastructure.

# 

# \# 14. Initial Task

# 

# Start with Phase 1 only.

# 

# Your first task is to:

# 

# 1\. Inspect the development environment.

# 2\. Verify the installed .NET SDK and Windows App SDK.

# 3\. Create the Solution and project structure.

# 4\. Configure project dependencies.

# 5\. Configure CommunityToolkit.Mvvm.

# 6\. Configure Dependency Injection and logging.

# 7\. Create the main WinUI 3 application window.

# 8\. Implement basic navigation.

# 9\. Create a minimal DashboardPage.

# 10\. Create README.md with setup and build instructions.

# 

# Do not start implementing AI functionality yet.

# 

# At the end:

# \- Build the complete Solution.

# \- Run available tests.

# \- Report created files and projects.

# \- Explain how to launch the application.

# \- List any remaining issues.

# 

# \*\*The primary goal is a clean, extensible foundation that can support all future phases without architectural rewrites.\*\*

