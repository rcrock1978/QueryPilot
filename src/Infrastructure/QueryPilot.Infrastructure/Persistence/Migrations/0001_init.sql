-- 0001_init.sql
-- Initial schema for QueryPilot. See data-model.md for the canonical
-- description. This file is embedded as a resource and applied via
-- the EF Core migration pipeline.

CREATE EXTENSION IF NOT EXISTS pgcrypto;
CREATE EXTENSION IF NOT EXISTS vector;

-- Tenants -------------------------------------------------------------------
CREATE TABLE tenant (
  id          uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  name        text NOT NULL,
  slug        text NOT NULL UNIQUE,
  status      text NOT NULL CHECK (status IN ('active','suspended')),
  created_at  timestamptz NOT NULL DEFAULT now(),
  updated_at  timestamptz NOT NULL DEFAULT now()
);

-- Users + memberships -------------------------------------------------------
CREATE TABLE app_user (
  id               uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  external_subject text NOT NULL UNIQUE,
  email            text NOT NULL,
  display_name     text,
  created_at       timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE user_tenant_membership (
  tenant_id   uuid NOT NULL REFERENCES tenant(id) ON DELETE CASCADE,
  user_id     uuid NOT NULL REFERENCES app_user(id) ON DELETE CASCADE,
  role        text NOT NULL CHECK (role IN ('Reader','Analyst','Author','Admin','TenantOwner')),
  status      text NOT NULL CHECK (status IN ('active','invited','disabled')),
  created_at  timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (tenant_id, user_id)
);

-- Datasources ---------------------------------------------------------------
CREATE TABLE datasource (
  id                  uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  tenant_id           uuid NOT NULL REFERENCES tenant(id) ON DELETE CASCADE,
  name                text NOT NULL,
  engine              text NOT NULL CHECK (engine IN ('postgres','snowflake','bigquery','sqlserver')),
  host                text,
  port                int,
  database_name       text,
  credential_ref      text NOT NULL,
  status              text NOT NULL CHECK (status IN ('active','disconnected','disabled')),
  schema_ingested_at  timestamptz,
  created_at          timestamptz NOT NULL DEFAULT now(),
  updated_at          timestamptz NOT NULL DEFAULT now(),
  UNIQUE (tenant_id, name)
);

CREATE INDEX ix_datasource_tenant ON datasource(tenant_id);

CREATE TABLE schema_metadata (
  id            uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  datasource_id uuid NOT NULL REFERENCES datasource(id) ON DELETE CASCADE,
  ingested_at   timestamptz NOT NULL DEFAULT now(),
  table_count   int NOT NULL,
  column_count  int NOT NULL,
  raw_manifest  jsonb NOT NULL,
  content_hash  text NOT NULL
);

CREATE TABLE schema_embedding (
  id            uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  datasource_id uuid NOT NULL REFERENCES datasource(id) ON DELETE CASCADE,
  kind          text NOT NULL CHECK (kind IN ('table','column','comment')),
  ref_name      text NOT NULL,
  text          text NOT NULL,
  embedding     vector(1536) NOT NULL,
  model         text NOT NULL,
  created_at    timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX ix_schema_embedding_datasource ON schema_embedding(datasource_id);
CREATE INDEX ix_schema_embedding_hnsw ON schema_embedding USING hnsw (embedding vector_cosine_ops);

-- Queries -------------------------------------------------------------------
CREATE TABLE query_request (
  id                  uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  tenant_id           uuid NOT NULL REFERENCES tenant(id) ON DELETE CASCADE,
  user_id             uuid NOT NULL REFERENCES app_user(id),
  datasource_id       uuid NOT NULL REFERENCES datasource(id),
  question            text NOT NULL,         -- redacted text
  redaction_map_id    uuid,
  conversation_id     uuid,
  status              text NOT NULL CHECK (status IN ('pending','clarifying','generated','executed','failed')),
  created_at          timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX ix_query_request_tenant_created ON query_request(tenant_id, created_at DESC);

CREATE TABLE generated_query (
  id                   uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  query_request_id     uuid NOT NULL UNIQUE REFERENCES query_request(id) ON DELETE CASCADE,
  sql_text             text NOT NULL,
  explanation          text NOT NULL,
  confidence           numeric(4,3) NOT NULL CHECK (confidence BETWEEN 0 AND 1),
  grounding_citations  jsonb NOT NULL,
  validation_status    text NOT NULL CHECK (validation_status IN ('passed','failed','skipped')),
  validation_reasons   jsonb NOT NULL DEFAULT '[]'::jsonb,
  created_at           timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE disambiguation_prompt (
  id                          uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  query_request_id            uuid NOT NULL REFERENCES query_request(id) ON DELETE CASCADE,
  question                    text NOT NULL,
  options                     jsonb NOT NULL,
  candidate_interpretations   jsonb NOT NULL DEFAULT '[]'::jsonb,
  answered_option_key         text,
  created_at                  timestamptz NOT NULL DEFAULT now(),
  answered_at                 timestamptz
);

CREATE TABLE redaction_map (
  id             uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  tenant_id      uuid NOT NULL REFERENCES tenant(id) ON DELETE CASCADE,
  encrypted_map  bytea NOT NULL,
  expires_at     timestamptz NOT NULL,
  created_at     timestamptz NOT NULL DEFAULT now()
);

-- Access policies -----------------------------------------------------------
CREATE TABLE access_policy (
  id                uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  tenant_id         uuid NOT NULL REFERENCES tenant(id) ON DELETE CASCADE,
  datasource_id     uuid NOT NULL REFERENCES datasource(id) ON DELETE CASCADE,
  subject_role      text,
  row_predicate     text,
  column_allowlist  text[],
  column_denylist   text[],
  priority          int NOT NULL,
  enabled           boolean NOT NULL DEFAULT true,
  created_at        timestamptz NOT NULL DEFAULT now(),
  updated_at        timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX ix_access_policy_tenant_datasource_priority
  ON access_policy(tenant_id, datasource_id, priority DESC);

-- Saved queries -------------------------------------------------------------
CREATE TABLE saved_query (
  id                   uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  tenant_id            uuid NOT NULL REFERENCES tenant(id) ON DELETE CASCADE,
  current_revision_id  uuid,
  name                 text NOT NULL,
  description          text,
  datasource_id        uuid NOT NULL REFERENCES datasource(id),
  owner_user_id        uuid NOT NULL REFERENCES app_user(id),
  created_at           timestamptz NOT NULL DEFAULT now(),
  updated_at           timestamptz NOT NULL DEFAULT now(),
  UNIQUE (tenant_id, name)
);

CREATE TABLE saved_query_revision (
  id              uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  saved_query_id  uuid NOT NULL REFERENCES saved_query(id) ON DELETE CASCADE,
  revision_number int NOT NULL,
  sql_text        text NOT NULL,
  parameters      jsonb NOT NULL DEFAULT '[]'::jsonb,
  created_by      uuid NOT NULL REFERENCES app_user(id),
  created_at      timestamptz NOT NULL DEFAULT now(),
  change_note     text,
  UNIQUE (saved_query_id, revision_number)
);

ALTER TABLE saved_query
  ADD CONSTRAINT fk_saved_query_current_revision
  FOREIGN KEY (current_revision_id) REFERENCES saved_query_revision(id) DEFERRABLE INITIALLY DEFERRED;

CREATE TABLE saved_query_tag (
  saved_query_id uuid NOT NULL REFERENCES saved_query(id) ON DELETE CASCADE,
  tag            text NOT NULL,
  PRIMARY KEY (saved_query_id, tag)
);

-- Audit log -----------------------------------------------------------------
CREATE TABLE audit_log_entry (
  id              uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  tenant_id       uuid NOT NULL,
  actor_user_id   uuid,
  action          text NOT NULL,
  resource_type   text,
  resource_id     uuid,
  outcome         text NOT NULL CHECK (outcome IN ('success','denied','failed')),
  details         jsonb NOT NULL DEFAULT '{}'::jsonb,
  correlation_id  uuid,
  created_at      timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX ix_audit_tenant_created ON audit_log_entry(tenant_id, created_at DESC);
CREATE INDEX ix_audit_actor_created ON audit_log_entry(actor_user_id, created_at DESC);
CREATE INDEX ix_audit_action_created ON audit_log_entry(action, created_at DESC);

-- Outbox --------------------------------------------------------------------
CREATE TABLE outbox_events (
  id            uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  aggregate_id  uuid NOT NULL,
  event_type    text NOT NULL,
  payload       jsonb NOT NULL,
  created_at    timestamptz NOT NULL DEFAULT now(),
  dispatched_at timestamptz
);

CREATE INDEX ix_outbox_pending ON outbox_events(created_at) WHERE dispatched_at IS NULL;
