---
name: kotlin-coroutines-stateflow
description: Enforces structured concurrency, Dispatcher injection, StateFlow/SharedFlow lifecycle safety, and CancellationException handling in Kotlin Android projects.
---

# Kotlin Coroutines & StateFlow Rules

## Structured Concurrency
- **NEVER** use `GlobalScope.launch`; always launch coroutines inside `viewModelScope`, `lifecycleScope`, or an injected application `CoroutineScope`.
- Always inject `CoroutineDispatcher` (`@IoDispatcher`, `@DefaultDispatcher`) instead of hardcoding `Dispatchers.IO` inside Repositories or UseCases so unit tests can substitute `StandardTestDispatcher`.

## Cancellation & Error Handling
- **NEVER** swallow `CancellationException` in `catch (e: Exception)` blocks; rethrow `CancellationException` or catch specific domain/I/O exceptions (`IOException`, `HttpException`).
- Use `SupervisorJob` when independent child coroutines should not cancel sibling operations on failure.

## StateFlow & Compose Safety
- Expose `StateFlow<T>` via `.stateIn(viewModelScope, SharingStarted.WhileSubscribed(5_000), initialValue)` to avoid wasting upstream resources when backgrounded.
- In UI layers, always collect with `collectAsStateWithLifecycle()` rather than `collectAsState()`.
