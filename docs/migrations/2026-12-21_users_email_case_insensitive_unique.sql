-- EventManagementSystem 2.0
-- Migration: enforce case-insensitive uniqueness for USERS.EMAIL.
-- Target: Oracle schema owner containing the USERS table (for example TEST).
--
-- IMPORTANT:
--   * Review and back up the target schema before applying.
--   * Run once, during an approved maintenance/release window.
--   * This migration creates one function-based unique index. It does not update
--     user rows and does not drop the existing USERS.EMAIL unique constraint.
--   * If the preflight finds duplicates, execution stops before index creation.
--   * Test this migration in staging before production.

SET SERVEROUTPUT ON;

PROMPT Checking for email values that collide under LOWER(EMAIL)...

DECLARE
    v_duplicate_groups PLS_INTEGER;
BEGIN
    SELECT COUNT(*)
      INTO v_duplicate_groups
      FROM (
          SELECT LOWER(email)
            FROM users
           WHERE email IS NOT NULL
           GROUP BY LOWER(email)
          HAVING COUNT(*) > 1
      );

    IF v_duplicate_groups > 0 THEN
        RAISE_APPLICATION_ERROR(
            -20001,
            'Cannot create UQ_USERS_EMAIL_LOWER: duplicate email values exist when compared case-insensitively. Review the preflight query and resolve duplicates through an approved account-maintenance process.'
        );
    END IF;

    DBMS_OUTPUT.PUT_LINE('Preflight passed: no case-insensitive duplicate email values found.');
END;
/

PROMPT Creating case-insensitive unique index UQ_USERS_EMAIL_LOWER...

CREATE UNIQUE INDEX UQ_USERS_EMAIL_LOWER
    ON USERS (LOWER(EMAIL));

PROMPT Verifying the function-based unique index...

SELECT
    i.index_name,
    i.uniqueness,
    e.column_expression,
    i.status
FROM user_indexes i
JOIN user_ind_expressions e
  ON e.index_name = i.index_name
 AND e.table_name = i.table_name
WHERE i.table_name = 'USERS'
  AND i.index_name = 'UQ_USERS_EMAIL_LOWER';

-- Expected: UQ_USERS_EMAIL_LOWER | UNIQUE | LOWER("EMAIL") | VALID
--
-- Rollback (only if explicitly approved):
-- DROP INDEX UQ_USERS_EMAIL_LOWER;
--
-- The existing ordinary unique constraint on USERS.EMAIL is intentionally
-- retained. Do not drop SYS_C00661858 as part of this migration.
