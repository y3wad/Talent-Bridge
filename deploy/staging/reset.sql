-- Empties the staging site (D99): everything except the Admin accounts, with their two-factor authentication.
-- staging.sh reset runs it in one transaction. The backend adds the default categories again when it starts.
DO $$
DECLARE
  emptied text;
BEGIN
  SELECT string_agg(format('%I.%I', schemaname, tablename), ', ') INTO emptied
  FROM pg_tables
  WHERE schemaname = 'public'
    AND tablename NOT IN ('__EFMigrationsHistory', 'Accounts', 'Admins', 'RefreshTokens', 'TwoFactorRecoveryCodes',
                          'TwoFactorEvents');
  EXECUTE 'TRUNCATE ' || emptied || ' RESTART IDENTITY';
END $$;

DELETE FROM "TwoFactorEvents" WHERE "AccountEmail" IN (SELECT "Email" FROM "Accounts" WHERE "Role" <> 'Admin');
-- Their sessions and recovery codes go with them.
DELETE FROM "Accounts" WHERE "Role" <> 'Admin';
