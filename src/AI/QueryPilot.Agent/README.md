# querypilot-agent

NL-to-SQL agent service for QueryPilot.

## Layout

```
querypilot_agent/
  agent/         # LangGraph ReAct runtime, explain agent, chart selector
  tools/         # Tool implementations exposed to the model
  models/        # IModelProvider ACL + OpenAI/Ollama adapters
  guardrails/    # PII redaction, prompt-injection + output classifiers
  proto/         # Generated gRPC stubs (committed for reproducible builds)
tests/           # Unit + AI eval + guardrail tests
```

## Development

```bash
uv sync
uv run ruff check .
uv run mypy .
uv run pytest -m "not integration and not eval"
```

## Configuration

Settings are read from environment variables prefixed with `QP_AGENT_` (see
`querypilot_agent/config.py`). A `.env.example` is provided.

## Generated stubs

`proto/` contains generated Python from `src/Shared/proto/agent.proto`. To
regenerate:

```bash
uv run python -m grpc_tools.protoc \
  -I ../../Shared/proto \
  --python_out=proto \
  --grpc_python_out=proto \
  ../../Shared/proto/agent.proto
```
