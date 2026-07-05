-- 0001_rls.sql
-- Tenant isolation via Postgres RLS (defense-in-depth). The application
-- also injects a tenant_id predicate; this script ensures that even a
-- buggy query that forgets the predicate cannot return rows from another
-- tenant. See data-model.md → "Audit log RLS (special case)" for the
-- asymmetry on audit_log_entry.

-- Helper: read the current tenant from session GUC (set by application).
CREATE OR REPLACE FUNCTION app_current_tenant() RETURNS uuid
LANGUAGE sql STABLE AS $$
  SELECT NULLIF(current_setting('app.tenant_id', true), '')::uuid
$$;

-- A standard role used for all read traffic. The application sets
-- app.tenant_id per request and queries run as this role.
DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'app_reader') THEN
    CREATE ROLE app_reader NOLOGIN;
  END IF;
  IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'app_writer') THEN
    CREATE ROLE app_writer NOLOGIN;
  END IF;
  IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'app_audit_writer') THEN
    CREATE ROLE app_audit_writer NOLOGIN;
  END IF;
END
$$;

-- Helper to enable RLS for tenant-scoped tables
CREATE OR REPLACE FUNCTION app_enable_rls(p_table text) RETURNS void
LANGUAGE plpgsql AS $$
BEGIN
  EXECUTE format('ALTER TABLE %I ENABLE ROW LEVEL SECURITY', p_table);
  EXECUTE format('ALTER TABLE %I FORCE ROW LEVEL SECURITY', p_table);
  EXECUTE format(
    'CREATE POLICY tenant_isolation ON %I
       USING (tenant_id = app_current_tenant())
       WITH CHECK (tenant_id = app_current_tenant())',
    p_table);
  EXECUTE format('GRANT SELECT, INSERT, UPDATE, DELETE ON %I TO app_reader, app_writer', p_table);
END
$$;

-- Apply RLS to every tenant-scoped table
SELECT app_enable_rls('datasource');
SELECT app_enable_rls('schema_metadata');   -- via datasource join in app, but tenant_id not stored
-- schema_metadata and schema_embedding don't carry tenant_id directly;
-- they are reached via datasource. We deny direct access and require
-- joins. The application applies the tenant filter via datasource lookup.
ALTER TABLE schema_metadata ENABLE ROW LEVEL SECURITY;
ALTER TABLE schema_metadata FORCE ROW LEVEL SECURITY;
CREATE POLICY schema_metadata_via_datasource ON schema_metadata
  USING (EXISTS (SELECT 1 FROM datasource d
                 WHERE d.id = schema_metadata.datasource_id
                   AND d.tenant_id = app_current_tenant()))
  WITH CHECK (EXISTS (SELECT 1 FROM datasource d
                      WHERE d.id = schema_metadata.datasource_id
                        AND d.tenant_id = app_current_tenant()));
GRANT SELECT, INSERT, UPDATE, DELETE ON schema_metadata TO app_reader, app_writer;

ALTER TABLE schema_embedding ENABLE ROW LEVEL SECURITY;
ALTER TABLE schema_embedding FORCE ROW LEVEL SECURITY;
CREATE POLICY schema_embedding_via_datasource ON schema_embedding
  USING (EXISTS (SELECT 1 FROM datasource d
                 WHERE d.id = schema_embedding.datasource_id
                   AND d.tenant_id = app_current_tenant()))
  WITH CHECK (EXISTS (SELECT 1 FROM datasource d
                      WHERE d.id = schema_embedding.datasource_id
                        AND d.tenant_id = app_current_tenant()));
GRANT SELECT, INSERT, UPDATE, DELETE ON schema_embedding TO app_reader, app_writer;

SELECT app_enable_rls('query_request');
SELECT app_enable_rls('generated_query');   -- joins via query_request; tenant_id not stored directly
ALTER TABLE generated_query ENABLE ROW LEVEL SECURITY;
ALTER TABLE generated_query FORCE ROW LEVEL SECURITY;
CREATE POLICY generated_query_via_request ON generated_query
  USING (EXISTS (SELECT 1 FROM query_request r
                 WHERE r.id = generated_query.query_request_id
                   AND r.tenant_id = app_current_tenant()))
  WITH CHECK (EXISTS (SELECT 1 FROM query_request r
                      WHERE r.id = generated_query.query_request_id
                        AND r.tenant_id = app_current_tenant()));
GRANT SELECT, INSERT, UPDATE, DELETE ON generated_query TO app_reader, app_writer;

SELECT app_enable_rls('access_policy');
SELECT app_enable_rls('saved_query');
SELECT app_enable_rls('saved_query_revision');   -- via saved_query
ALTER TABLE saved_query_revision ENABLE ROW LEVEL SECURITY;
ALTER TABLE saved_query_revision FORCE ROW LEVEL SECURITY;
CREATE POLICY saved_query_revision_via_sq ON saved_query_revision
  USING (EXISTS (SELECT 1 FROM saved_query sq
                 WHERE sq.id = saved_query_revision.saved_query_id
                   AND sq.tenant_id = app_current_tenant()))
  WITH CHECK (EXISTS (SELECT 1 FROM saved_query sq
                      WHERE sq.id = saved_query_revision.saved_query_id
                        AND sq.tenant_id = app_current_tenant()));
GRANT SELECT, INSERT, UPDATE, DELETE ON saved_query_revision TO app_reader, app_writer;

SELECT app_enable_rls('saved_query_tag');
SELECT app_enable_rls('redaction_map');

-- Audit log: ASYMMETRIC. Read restricted to current tenant; write
-- restricted to the dedicated app_audit_writer role which BYPASSES RLS
-- (so the audit writer can record entries on behalf of any tenant).
-- Per data-model.md, UPDATE/DELETE are revoked at the GRANT level
-- (no policy needed; the role simply lacks the privilege).
ALTER TABLE audit_log_entry ENABLE ROW LEVEL SECURITY;
ALTER TABLE audit_log_entry FORCE ROW LEVEL SECURITY;
CREATE POLICY audit_log_read ON audit_log_entry
  FOR SELECT
  USING (tenant_id = app_current_tenant());
CREATE POLICY audit_log_admin_write ON audit_log_entry
  FOR INSERT
  TO app_audit_writer
  WITH CHECK (true);

REVOKE INSERT, UPDATE, DELETE ON audit_log_entry FROM app_reader, app_writer;
GRANT  SELECT                ON audit_log_entry TO   app_reader, app_writer;
GRANT  INSERT                ON audit_log_entry TO   app_audit_writer;

-- Membership and user tables: tenant-scoped via membership, not via
-- tenant_id column. RLS by membership lookup.
ALTER TABLE user_tenant_membership ENABLE ROW LEVEL SECURITY;
ALTER TABLE user_tenant_membership FORCE ROW LEVEL SECURITY;
CREATE POLICY membership_tenant ON user_tenant_membership
  USING (tenant_id = app_current_tenant())
  WITH CHECK (tenant_id = app_current_tenant());
GRANT SELECT, INSERT, UPDATE, DELETE ON user_tenant_membership TO app_reader, app_writer;

ALTER TABLE app_user ENABLE ROW LEVEL SECURITY;
ALTER TABLE app_user FORCE ROW LEVEL SECURITY;
CREATE POLICY user_via_membership ON app_user
  USING (EXISTS (SELECT 1 FROM user_tenant_membership m
                 WHERE m.user_id = app_user.id
                   AND m.tenant_id = app_current_tenant()))
  WITH CHECK (true);
GRANT SELECT, INSERT, UPDATE, DELETE ON app_user TO app_reader, app_writer;

-- Cleanup
DROP FUNCTION app_enable_rls(text);
