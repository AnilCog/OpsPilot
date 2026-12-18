# Increment 3 authorization rules — recorded before implementation

- Admin has explicit administrative access to all projects/tasks and exclusively manages project membership and the account directory.
- Non-Admins see only projects for which a ProjectMember row exists. Guessing another project's/task's ID returns 404; unscoped lists include only visible records. Global-role gates may return 403 before looking up a resource.
- A Project Manager may create projects (automatic management membership), and manage project/task data only with CanManage=true membership. A regular PM membership grants reads only. Only Admin can delegate management, and only to users with the global Project Manager role.
- Developer members can view project tasks. They may change title/description and development status only on tasks assigned to them. Allowed transitions: To Do -> In Progress; In Progress -> To Do or Ready for Test; Ready for Test -> In Progress. Keeping the current status is allowed.
- Tester members can view project tasks and change testing notes or status only. Transitions: Ready for Test -> Testing; Testing -> Done or In Progress. Keeping the current status is allowed. They cannot change task content/assignment/dates/priority.
- Admin/managing PM can create tasks, edit all task fields, assign/unassign and archive. Task project is immutable after creation. Every assignee must be an existing, unlocked, recognized-role member of the same project (including Admins if assigned). Creator is taken from the authenticated identity, never the request.
- Archived tasks and tasks under Archived projects are read-only. Managers may unarchive a project via existing project edit; task restoration is not in scope. Removing membership is blocked while that user has unarchived assignments in the project; reassign or archive first. Historical assignments/creator information are retained.
- SQL rowversion is required on task edits/archive; stale versions return 409 with a reload message. Mutations use serializable transactions so membership removal cannot race assignment/authorization checks. No task hard-delete endpoint.
- Existing projects without membership remain accessible to Admin only until Admin grants membership. No permissions are inferred from OwnerName display text. Existing tasks retain IDs/data; legacy creator can remain null rather than inventing an identity.

This policy is enforced in backend queries/actions, independently of React controls. JWT/HttpOnly/CSRF/session behavior is preserved. Issues, risks, governance and releases remain outside this increment.
