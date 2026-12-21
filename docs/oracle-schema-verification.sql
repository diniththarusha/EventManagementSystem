-- EventManagementSystem 2.0 - Oracle uniqueness/schema verification
-- READ-ONLY diagnostic queries. Run while connected as the schema owner (for example TEST).
-- This script does not create, alter, or delete database objects or data.

-- 1. List primary-key, unique, and foreign-key constraints and their columns.
SELECT
    c.table_name,
    c.constraint_name,
    CASE c.constraint_type
        WHEN 'P' THEN 'PRIMARY KEY'
        WHEN 'U' THEN 'UNIQUE'
        WHEN 'R' THEN 'FOREIGN KEY'
        WHEN 'C' THEN 'CHECK'
        ELSE c.constraint_type
    END AS constraint_type,
    LISTAGG(cc.column_name, ', ') WITHIN GROUP (ORDER BY cc.position) AS columns,
    c.status,
    c.validated
FROM user_constraints c
LEFT JOIN user_cons_columns cc
    ON cc.constraint_name = c.constraint_name
   AND cc.table_name = c.table_name
WHERE c.table_name IN ('USERS', 'REGISTRATIONS', 'ATTENDANCE')
GROUP BY
    c.table_name, c.constraint_name, c.constraint_type, c.status, c.validated
ORDER BY c.table_name, c.constraint_type, c.constraint_name;

-- 2. List unique indexes, including function-based index expressions.
-- For case-insensitive email uniqueness, look for a unique index on LOWER(EMAIL)
-- (or an equivalent normalized expression), not merely a unique index on EMAIL.
SELECT
    i.table_name,
    i.index_name,
    i.uniqueness,
    ic.column_position,
    ic.column_name,
    ie.column_expression
FROM user_indexes i
LEFT JOIN user_ind_columns ic
    ON ic.index_name = i.index_name
   AND ic.table_name = i.table_name
LEFT JOIN user_ind_expressions ie
    ON ie.index_name = ic.index_name
   AND ie.table_name = ic.table_name
   AND ie.column_position = ic.column_position
WHERE i.table_name IN ('USERS', 'REGISTRATIONS', 'ATTENDANCE')
  AND i.uniqueness = 'UNIQUE'
ORDER BY i.table_name, i.index_name, ic.column_position;

-- 3. Check for duplicate email addresses using the application's comparison rule.
-- Any returned row must be investigated before adding a unique constraint/index.
SELECT LOWER(TRIM(email)) AS normalized_email, COUNT(*) AS duplicate_count
FROM users
GROUP BY LOWER(TRIM(email))
HAVING COUNT(*) > 1
ORDER BY duplicate_count DESC;

-- 4. Check for duplicate event/user registrations.
SELECT event_id, user_id, COUNT(*) AS duplicate_count
FROM registrations
GROUP BY event_id, user_id
HAVING COUNT(*) > 1
ORDER BY duplicate_count DESC;

-- 5. Check for duplicate or NULL QR tokens.
SELECT qr_token, COUNT(*) AS token_count
FROM registrations
GROUP BY qr_token
HAVING qr_token IS NULL OR COUNT(*) > 1
ORDER BY token_count DESC;

-- Expected protections to confirm:
-- USERS: unique email rule compatible with LOWER(email) lookup; primary key on USER_ID.
-- REGISTRATIONS: unique (EVENT_ID, USER_ID), unique QR_TOKEN, primary key on REGISTRATION_ID.
-- ATTENDANCE: unique REGISTRATION_ID (already confirmed from the supplied TEST DDL).
-- Do not apply DDL based only on this report. Review current constraints, existing data,
-- application naming conventions, and deployment approvals with the database owner first.
