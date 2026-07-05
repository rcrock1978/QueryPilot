"""Centralized configuration for the QueryPilot agent service.

Settings are read from environment variables prefixed with ``QP_AGENT_``.
See ``.env.example`` for the full list.
"""

from __future__ import annotations

from functools import lru_cache

from pydantic import Field
from pydantic_settings import BaseSettings, SettingsConfigDict


class AgentSettings(BaseSettings):
    """Service-level configuration."""

    model_config = SettingsConfigDict(
        env_prefix="QP_AGENT_",
        env_file=".env",
        env_file_encoding="utf-8",
        case_sensitive=False,
        extra="ignore",
    )

    environment: str = Field(default="development", description="dev|staging|prod")
    service_name: str = Field(default="querypilot-agent")
    log_level: str = Field(default="INFO")
    log_json: bool = Field(default=True)

    # gRPC server
    grpc_host: str = Field(default="0.0.0.0")
    grpc_port: int = Field(default=5181)

    # Model provider
    model_provider: str = Field(default="openai", description="openai|ollama")
    model_name: str = Field(default="gpt-4o")
    model_api_key: str | None = Field(default=None)
    model_base_url: str | None = Field(default=None)
    model_temperature: float = Field(default=0.0)

    # Guardrails
    pii_redaction_enabled: bool = Field(default=True)
    injection_classifier_enabled: bool = Field(default=True)
    output_classifier_enabled: bool = Field(default=True)
    injection_max_per_conversation: int = Field(default=2)
    confidence_threshold: float = Field(default=0.7)

    # Telemetry
    otel_endpoint: str | None = Field(default=None)
    otel_insecure: bool = Field(default=True)


@lru_cache(maxsize=1)
def get_settings() -> AgentSettings:
    """Return a cached settings instance."""

    return AgentSettings()
