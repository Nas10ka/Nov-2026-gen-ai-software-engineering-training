# Repository Guidelines

These guidelines apply to SupportDesk AI in `homework-2/`. Run commands from this directory unless noted.

## Project Structure and Module Organization

- `src/backend/` contains the .NET 11 API. Controllers handle HTTP, services own ticket and import workflows, validators check inputs, and repositories manage storage.
- `src/frontend/` contains the React, TypeScript, and Tailwind dashboard. Within `src/frontend/src/`, use `components/` for UI, `context/` for shared state, and `api/` for requests.
- `tests/` holds xUnit suites, sample data in `fixtures/`, and Playwright tests in `e2e/`. Frontend tests live in `src/frontend/src/__tests__/`. Keep documentation in `docs/` and screenshots in `docs/screenshots/`.

## Build, Test, and Development Commands

Use .NET SDK 11, Node.js 20+, npm, and Python 3.

- `./run-all.sh start` starts the API on port 5050 and the dashboard on 5173.
- `dotnet build SupportTickets.sln` builds the backend and test projects.
- In `src/frontend/`, run `npm install` for dependencies, `npm run typecheck` for static checks, and `npm run build` for the production bundle.
- `./run-all.sh verify` runs both test suites, coverage checks, the frontend build, and live browser tests.

## Coding Style and Naming Conventions

Use four spaces in C# and two in TypeScript and TSX. Use PascalCase for C# types, C# methods, and React components. Use camelCase for local variables. Match the existing file-scoped C# namespaces and single quotes in TypeScript. Use the typed API client and preserve the API's snake_case JSON fields.

## Testing Guidelines

Run `dotnet test SupportTickets.sln` for xUnit. In `src/frontend/`, run `npm test` for Vitest with Testing Library and MSW. For browser tests, install Chromium with `npx playwright install chromium`, then run `npm run test:e2e` there. Use `*Tests.cs` for xUnit, `*.test.ts` or `*.test.tsx` for Vitest, and `*.spec.ts` for Playwright.

Cover changed behavior with automated tests and include regression cases for fixes. Before merging application changes, pass `./run-all.sh verify`. Backend and frontend aggregate line coverage must each exceed **85%**.

## Commit and Pull Request Guidelines

Use plain, descriptive commit subjects such as `Fix duplicate tickets on retry`. Submit coursework from `homework-2-submission` to `main` on your fork. Explain the change, AI workflow, and verification steps. Link related issues when available. Include 3–5 screenshots or demos for submissions, and embed key screenshots in the PR.

## Agent Instructions

Run every chat with `/caveman`.
