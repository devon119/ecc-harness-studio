---
name: jetpack-compose-mvvm
description: Jetpack Compose + MVVM implementation workflow covering stateless screen composables, StateFlow state hoisting, rememberSaveable, and Compose UI testing.
---

# Jetpack Compose + MVVM Workflow

## State Hoisting & Stateless Screens
- Separate every screen into a **stateful route composable** (obtaining `hiltViewModel()` and collecting `collectAsStateWithLifecycle()`) and a **stateless content composable** accepting `(uiState, onEvent)` for easy `@Preview` and UI testing.
- Pass immutable collections or `@Immutable` / `@Stable` state wrappers to minimize unnecessary recompositions.

## Side Effects & Navigation
- Use `LaunchedEffect(key)` for one-shot effects tied to state keys and `DisposableEffect` for listener registration/cleanup.
- Never trigger navigation or `ViewModel` mutations directly inside composition; invoke callbacks from user interaction lambdas or `LaunchedEffect`.

## Testing Workflow
- Test `ViewModel` state transitions with `runTest` (`kotlinx-coroutines-test`) and `app.cash.turbine`.
- Test stateless Compose UI with `createComposeRule()` using semantic tags (`Modifier.testTag(...)`) and `onNodeWithTag(...).assertIsDisplayed()`.
