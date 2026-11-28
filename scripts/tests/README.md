# GoldEx maintained behavior test suite

This folder contains Node tests for browser behavior.

Run after relevant JavaScript behavior changes, from the project root:

    node --test scripts/tests/*.test.mjs

Tests exercise real JavaScript functions with controlled environment mocks: appearance state transitions, calculator RTL interactions, native navigation/focus/teardown, desktop Liquid Dock state, notification permissions/navigation, palette-picker gestures, mobile quick-create, responsive dialogs, invoice visibility/ResizeObserver lifecycle.

Do not add tests solely to verify a CSS selector, Razor attribute, or visual spacing. Simple UI changes need targeted source review and visual inspection in the actual app when feasible. Some mixed retained tests still have static guards; avoid expanding those.

The separate .NET unit/integration tests and financial/business logic tests must be kept. See AGENTS.md for the current test maintenance policy.
