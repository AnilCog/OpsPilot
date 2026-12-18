# OpsPilot — Project Overview and Codex Development Handoff

## 1. Project Overview

**Project Name:** OpsPilot — Project Operations and Governance Platform

OpsPilot is a full-stack enterprise application for managing projects, tasks, teams, software issues, risks, approvals, releases, and project health.

The application will be developed incrementally. It is also a practical learning project for implementing 14 React concepts in real features instead of creating separate demonstration applications.

### Technology Stack

- **Frontend:** React with Vite and JavaScript (JSX)
- **Backend:** ASP.NET Core Web API
- **Framework:** .NET 10 LTS, provided the environment supports it
- **Database:** Microsoft SQL Server
- **ORM:** Entity Framework Core with SQL Server provider
- **Authentication:** JWT-based authentication
- **Authorization:** Role-based and resource-level authorization
- **State management:** Redux Toolkit
- **Routing:** React Router
- **Testing:** Appropriate frontend and backend unit/integration tests
- **Development environment:** VS Code

Use stable, compatible package versions. Inspect the installed SDKs and existing package versions before changing them.

## 2. Application Modules

### Module 1: Authentication and User Management
- Login and logout.
- User registration or administrator-managed user creation.
- Secure password hashing.
- JWT authentication and appropriate token lifecycle management.
- Roles: Administrator, Project Manager, Developer, and Tester.
- Protected frontend routes.
- Server-side role and resource authorization.
- User and project membership management.

### Module 2: Project Management
- Create, view, edit, and archive projects.
- Store project name, description, owner, start date, target date, and status.
- Assign project members and roles.
- Search, filter, sort, and paginate projects.
- Display project details and progress.

### Module 3: Task Management
- Create and assign tasks.
- Track status, priority, deadlines, and descriptions.
- Filter tasks by project, assignee, status, and priority.
- Update task status.
- Display task details and overdue tasks.

### Module 4: Issues and Governance
- Create and track bugs and project issues.
- Set severity, priority, owner, and resolution status.
- Record risks, mitigation actions, and review findings.
- Maintain history for important changes.

### Module 5: Release Management
- Create release records.
- Attach release notes and supporting evidence.
- Request release approvals.
- Track approval decisions and deployment status.
- Maintain release history.

### Module 6: Project Health Dashboard
- Show total projects, open tasks, overdue tasks, unresolved issues, and pending approvals.
- Display project progress and health indicators.
- Provide search, filters, and summary charts.
- Calculate metrics from actual database records rather than hardcoded sample values.

## 3. All 14 React Learning Topics

Every topic must be implemented in the actual application, documented, and tested. Do not mark a topic complete merely because its name appears in a file or document.

| # | Required topic | Planned implementation |
|---|---|---|
| 1 | Environment Files Setup | Configure development and production API URLs using Vite environment files. |
| 2 | Controlled Component | Build project and task forms using React state and controlled inputs. |
| 3 | Uncontrolled Component | Use refs for appropriate file inputs or other uncontrolled fields. |
| 4 | React Fragments | Render grouped UI elements without unnecessary wrapper elements. |
| 5 | Custom Hooks Implementation | Implement reusable hooks such as `useProjects`, `useTasks`, and `useDebounce`. |
| 6 | Render Props and HOC in Class and Functional Components | Implement and demonstrate both patterns with practical reusable UI or permission-related behavior. |
| 7 | DOM Manipulation Using Refs and Forwarding Refs | Implement focus management, reusable input refs, and dialog or form interactions. |
| 8 | Protected Routes | Protect authenticated pages and restrict role-specific routes. |
| 9 | JavaScript Cookies vs Local Storage vs Session Storage | Demonstrate their differences and appropriate uses. Do not store sensitive tokens in local storage as the default authentication design. |
| 10 | State Management Using Redux with Redux Toolkit | Configure a store, slices, reducers, actions, selectors, dispatch, and asynchronous API workflows. |
| 11 | Implement PureComponent by Extending PureComponent Class | Create a small class-based component, such as a task list, and demonstrate shallow comparison behavior. |
| 12 | Implement Pure Component Using Memo | Use `React.memo` for appropriate functional components and verify render behavior. |
| 13 | Code Splitting and Lazy Loading | Lazy-load reports, issue management, release management, and other feature pages. |
| 14 | Debug React App | Demonstrate debugging rendering, state updates, API requests, routing, and runtime errors. |

### Requirements for teaching the React topics

For every topic, Codex should:

1. Explain the concept in beginner-friendly language.
2. Explain when it is useful and its limitations.
3. Identify the exact file locations.
4. Provide complete implementation code.
5. Integrate it into the application.
6. Explain the relevant code and data flow.
7. Provide steps to run and test the feature.
8. Include expected results and troubleshooting guidance.
9. Include relevant interview questions and answers.
10. Update a learning checklist showing completion status.

Where a concept is primarily educational, such as `PureComponent`, `render props`, or HOCs, include a dedicated demonstration within the application or a clearly organized example module. Avoid forcing obsolete patterns into production-critical code.

## 4. Planned Development Phases

### Phase 0 — Repository Inspection and Baseline

Before making changes:

- Inspect the complete current working directory.
- Identify the Git repository root and current branch.
- Check Git status and preserve existing uncommitted work.
- Inspect all relevant project files, including `.csproj`, `package.json`, configuration files, controllers, components, and tests.
- Check installed .NET SDKs, Node.js, npm, and SQL Server connectivity where possible.
- Determine what is already implemented, incomplete, broken, or missing.
- Run existing tests and builds when possible.
- Document the baseline and any environment limitations.

**Deliverable:** A repository assessment and an implementation plan based on the actual code, not assumptions.

### Phase 1 — Working Full-Stack Foundation

- Ensure the React + Vite application starts successfully.
- Ensure the ASP.NET Core API starts successfully.
- Configure SQL Server and EF Core.
- Use EF Core migrations for schema management.
- Configure the API base URL through Vite environment files.
- Implement project CRUD operations and appropriate validation.
- Connect React to the real API.
- Verify that records persist in SQL Server after restarting the API.
- Implement proper loading, empty, success, and error states.
- Add initial automated tests.

**Acceptance criteria:** A user can create, view, and update projects through React, with data persisted in SQL Server.

### Phase 2 — Core React Fundamentals

Implement and document:

- Environment files.
- Controlled components.
- Uncontrolled components.
- React fragments.
- Custom hooks.
- DOM refs and `forwardRef`.

Integrate each concept into a real application feature.

### Phase 3 — Authentication and Authorization

- Implement login and logout.
- Hash passwords securely.
- Add JWT validation on the API.
- Implement secure token handling and expiry.
- Add role-based authorization on the server.
- Implement protected frontend routes.
- Enforce project membership and resource-level access.
- Prevent unauthorized users from reading or modifying restricted records.
- Test unauthenticated, unauthorized, and authorized requests.

Use a secure authentication design. Prefer an appropriately configured HttpOnly, Secure, SameSite cookie for browser-based token handling where compatible with the architecture, with CSRF protections when required. If bearer tokens are used instead, document the storage and refresh-token strategy and its risks. Do not treat hiding a frontend button as authorization.

### Phase 4 — Advanced React Patterns

Implement:

- Render props.
- Higher-order components (HOCs).
- Class-based and functional examples where applicable.
- Redux Toolkit store and slices.
- Reducers, actions, selectors, and dispatch.
- Async API operations.
- Cookies versus local storage versus session storage.

Use Redux Toolkit for suitable shared application state. Avoid duplicating server state unnecessarily or introducing Redux for every local input.

### Phase 5 — Performance and Code Splitting

Implement:

- A demonstration of `PureComponent`.
- A demonstration of `React.memo`.
- Lazy loading and route-level code splitting.
- Stable props and appropriate memoization.
- Render and performance debugging.

Verify improvements through React DevTools or another suitable method rather than assuming memoization improves performance.

### Phase 6 — Complete Business Modules

Finish the issue tracking, governance, release management, and dashboard modules.

Ensure that data, authorization, validation, and error handling are implemented end to end.

### Phase 7 — Testing, Security, and Final Verification

- Run frontend and backend builds.
- Run all automated tests.
- Verify database migrations on a clean development database.
- Test authentication and role boundaries.
- Test validation and error scenarios.
- Check API integration and persistence.
- Check browser console and network errors.
- Verify responsive layouts.
- Review secrets, CORS configuration, logging, and production configuration.
- Document setup, execution, testing, and troubleshooting.
- Update the React learning checklist with evidence of completion.

## 5. Current Starter Project and Expected Inspection

A Phase 1 starter ZIP was previously prepared with the following intended layout:

```text
OpsPilot/
├── supportpilot-client/
│   ├── src/
│   │   ├── App.jsx
│   │   ├── App.css
│   │   ├── index.css
│   │   ├── main.jsx
│   │   └── services/
│   │       └── projectService.js
│   ├── .env.development
│   ├── .env.production
│   └── package.json
├── OpsPilot.Api/
│   ├── Controllers/
│   │   ├── ProjectsController.cs
│   │   └── TasksController.cs
│   ├── Data/
│   │   └── OpsPilotDbContext.cs
│   ├── Models/
│   │   ├── ProjectItem.cs
│   │   └── WorkTask.cs
│   ├── Program.cs
│   └── OpsPilot.Api.csproj
└── README.md
```

**Important:** This is the expected starter layout, not confirmation that the extracted repository currently matches it. Inspect the actual files and preserve or reconcile any differences before implementation.

Previously identified limitations:

- The starter was not confirmed to build successfully.
- React dependency installation was not verified.
- SQL Server connectivity and migrations were not verified.
- End-to-end API integration was not verified.
- Authentication and authorization were not implemented.
- Most of the 14 React topics remain to be implemented and tested.

Do not recreate the project blindly if a valid implementation already exists.

## 6. Database Design

Start with the entities required for the current feature and expand incrementally.

Potential entities include:

- `Users`
- `Roles` or ASP.NET Core Identity role tables
- `Projects`
- `ProjectMembers`
- `Tasks`
- `Issues`
- `Risks`
- `ReleaseRecords`
- `ReleaseApprovals`
- `Attachments` or attachment metadata
- `AuditLogs`
- Refresh-token records, if applicable to the selected authentication design

Use proper primary keys, foreign keys, indexes, constraints, and timestamps.

Important requirements:

- Store password hashes, never plaintext passwords.
- Validate ownership and membership before returning protected data.
- Use database transactions for operations requiring atomicity.
- Avoid storing uploaded files directly in SQL Server unless there is a justified requirement; store file metadata and use an appropriate file-storage mechanism.
- Use EF Core migrations for schema changes.
- Never commit credentials or secrets to Git.
- Use least-privilege database access where practical.

## 7. Code Quality and Architecture

- Use a consistent folder structure and naming convention.
- Separate API controllers, services, data access, and models/DTOs where justified.
- Keep API contracts explicit and validate incoming requests.
- Use asynchronous database calls.
- Return appropriate HTTP status codes.
- Avoid putting all application logic in controllers or React components.
- Use a central error-handling strategy where appropriate.
- Configure CORS for known frontend origins.
- Do not expose production secrets in frontend environment variables.
- Keep the application understandable for a learner; do not introduce unnecessary abstractions merely to appear enterprise-grade.

## 8. Documentation Deliverables

Maintain the following documentation:

1. `README.md` — overview, prerequisites, setup, configuration, and execution instructions.
2. `docs/PROJECT_PLAN.md` — modules, phases, and architecture.
3. `docs/REACT_LEARNING_GUIDE.md` — all 14 React topics with file references and examples.
4. `docs/DATABASE.md` — entities, relationships, and migration instructions.
5. `docs/API.md` — endpoints, request/response examples, and authorization requirements.
6. `docs/TESTING.md` — test commands and verification scenarios.
7. `docs/PROGRESS.md` — completed, in-progress, and remaining work, with evidence.

Documentation must describe actual implemented behavior, not planned or hypothetical behavior.

## 9. Definition of Done

The project is complete only when:

- The frontend and backend build successfully.
- The application starts using documented instructions.
- SQL Server connectivity and database migrations work.
- Project and task operations persist correctly.
- Authentication and server-side role-based authorization work.
- Restricted resources cannot be accessed by unauthorized users.
- All 14 React topics have working demonstrations, explanations, and tests or reproducible verification steps.
- The issue, governance, release, and dashboard modules work end to end.
- Automated tests pass.
- Configuration and secrets are handled safely.
- The README and learning documentation match the implementation.
- The progress checklist identifies any genuine remaining limitations.

Do not claim completion based only on creating files. Report the actual commands executed, test results, unresolved issues, and any checks that could not be run.

## 10. Instructions to Codex

Treat this document as the project specification.

1. Inspect the repository before changing anything.
2. Report the baseline and identify the actual missing work.
3. Continue from existing code rather than replacing working features.
4. Implement the application incrementally, starting with build and runtime correctness.
5. Use the specified technology stack unless a verified compatibility issue requires a documented adjustment.
6. Implement and verify each React topic in a real feature or dedicated demonstration.
7. Run builds and tests after meaningful changes.
8. Fix discovered failures before moving to later phases where practical.
9. Maintain progress documentation as implementation proceeds.
10. At the end, provide a clear summary of completed work, files changed, test results, and remaining limitations.

**Primary objective:** Deliver a functioning, secure, full-stack OpsPilot application while making all 14 React topics practical, understandable, and verifiably complete.
