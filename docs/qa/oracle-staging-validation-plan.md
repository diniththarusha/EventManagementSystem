# Oracle staging validation plan

This checklist is for the EventManagementSystem 2.0 QA branch. Execute it only against a dedicated, disposable Oracle staging schema with test accounts and test events. Do not run concurrency or negative-write tests against production.

## 1. Record the target schema and environment

The repository owner reports that the case-insensitive email index migration was executed while connected to the Oracle schema named `TEST`. The reported index is therefore expected to be `TEST.UQ_USERS_EMAIL_LOWER`, provided the SQL Developer session's current schema was `TEST` and no schema remapping or synonym changed name resolution. This records the reported schema; it does not establish whether TEST is staging or production, or whether other applications share its USERS table.

Run this read-only query in the same SQL Developer connection to verify the session identity:

```sql
SELECT
    SYS_CONTEXT('USERENV', 'SESSION_USER') AS session_user,
    SYS_CONTEXT('USERENV', 'CURRENT_SCHEMA') AS current_schema,
    SYS_CONTEXT('USERENV', 'DB_NAME') AS database_name
FROM dual;
```

If the current schema is not TEST, stop and ask the database owner to confirm which schema resolved the unqualified USERS table when the migration was executed. Also confirm that TEST is a dedicated EventManagementSystem staging schema before running any write/concurrency tests. Do not assume it is staging merely because it is named TEST.

Confirm the function-based index:

```sql
SELECT i.index_name, i.table_name, i.uniqueness, i.status,
       e.column_expression
FROM user_indexes i
JOIN user_ind_expressions e
  ON e.index_name = i.index_name
 AND e.table_name = i.table_name
WHERE i.index_name = 'UQ_USERS_EMAIL_LOWER';
```

Expected: table `USERS`, uniqueness `UNIQUE`, status `VALID`, expression `LOWER("EMAIL")`.

## 2. Preconditions

- Use a recent staging schema copy or a separately provisioned test schema; never point the test application at production.
- Confirm a restorable backup/snapshot exists and document the restore owner and procedure.
- Configure staging-only Oracle credentials, SMTP test sink/mailbox, HTTPS URL, and any wallet files through secrets/runtime mounts. Do not commit credentials.
- Create clearly identifiable test users and events. Record their IDs so they can be cleaned up through the application's supported admin workflow.
- Ensure no real attendees or real notification recipients are involved.
- Capture the application build/commit SHA and the Oracle schema name before testing.

## 3. Email case-insensitive uniqueness

1. Register a staging test user with a unique address such as `ems-qa-<run-id>@example.invalid`.
2. Attempt registration with the same address using different capitalization and surrounding whitespace.
3. Expected: the second registration is rejected as an existing account; no second USERS row is created.
4. Test login with a different capitalization of the registered address. Expected: the same account is found and authentication succeeds with the correct password.
5. Confirm the original account remains usable and no user rows were modified by the index migration itself.

Use only reserved test addresses and the application's normal registration/login flow. Do not manually insert duplicate accounts.

## 4. Registration capacity and concurrency

Prepare a scheduled staging event with a known capacity and no existing registrations. Use separate test accounts and submit more simultaneous registration requests than the event capacity.

Expected:
- No more than the configured capacity is confirmed.
- Remaining eligible requests are waitlisted according to the application's documented ordering.
- No duplicate event/user registration is created.
- All requests complete without an unhandled application error.
- The final counts in the UI and Oracle agree.

Repeat with two or more simultaneous requests competing for the final available place. Record request timestamps, response outcomes, event ID, and final confirmed/waitlisted counts.

## 5. Waitlist promotion

1. Create confirmed registrations up to capacity and at least two waitlisted registrations.
2. Cancel one confirmed registration using the supported application workflow.
3. Expected: the oldest eligible waitlisted registration is promoted first, with no over-capacity condition.
4. Increase event capacity through the admin UI and verify promotion order and final counts.
5. Verify cancelled/completed events do not accept new registrations.

## 6. QR check-in and duplicate scans

- Check in a confirmed staging registration using QR scan.
- Scan the same ticket again and verify the operation is idempotent and does not create a second attendance record.
- Attempt check-in for a waitlisted registration, a cancelled/completed event, and a ticket belonging to a different event. Each must be rejected.
- Verify manual check-in follows the same eligibility rules.
- Confirm one attendance row per registration and that the database-generated `CHECKED_IN_AT` value is populated.

## 7. Notifications, SMTP and operational checks

- Route all messages to a staging-only SMTP sink/mailbox.
- Verify registration, waitlist, cancellation, and event-change notifications as applicable.
- Confirm SMTP failure is handled safely and does not expose credentials or connection details.
- Verify `/health/live` returns success when the process is running.
- Verify `/health/ready` succeeds when Oracle is reachable and returns 503 when the staging database is unavailable.
- Test Docker runtime with the non-root user and staging wallet mount permissions.
- Test QR camera permission denial/retry in supported browsers over HTTPS.

## 8. Evidence and exit criteria

Attach or record:
- Schema/environment identity query output (mask hostnames or sensitive identifiers if needed).
- Index verification output.
- Application commit SHA and CI run URL.
- Registration concurrency inputs and final confirmed/waitlisted counts.
- Waitlist promotion order.
- QR/manual check-in results and attendance-row count.
- SMTP sink evidence and health endpoint results.
- Docker/browser test results.
- Backup/restore owner and rollback decision.

Release readiness requires all applicable checks to pass, no unexplained data discrepancies, and explicit sign-off from the repository owner and database owner. A CI pass alone does not establish Oracle integration or production readiness.

## 9. Cleanup

Use the application's supported admin workflows to cancel test events and remove test-only data only where the project's retention rules permit. If database-level cleanup is required, obtain database-owner approval, take a fresh backup, scope statements to recorded test IDs, and have the owner review them before execution. Never run broad DELETE/TRUNCATE statements as part of this checklist.
