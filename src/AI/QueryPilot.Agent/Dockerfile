# syntax=docker/dockerfile:1.7
# QueryPilot Python 3.12 NL-to-SQL agent — multi-stage, non-root, distroless runtime.

FROM python:3.12-slim AS build
WORKDIR /app
RUN pip install --no-cache-dir hatchling==1.25.0
COPY src/AI/QueryPilot.Agent/pyproject.toml ./
COPY src/AI/QueryPilot.Agent/README.md ./
COPY src/AI/QueryPilot.Agent/querypilot_agent ./querypilot_agent
RUN pip wheel --no-cache-dir --wheel-dir /wheels .

FROM gcr.io/distroless/cc-debian12:nonroot AS runtime
WORKDIR /app
COPY --from=build /wheels /wheels
RUN pip install --no-cache-dir --find-links /wheels querypilot-agent && \
    rm -rf /wheels
USER 10001:10001
ENV PYTHONUNBUFFERED=1 \
    PYTHONDONTWRITEBYTECODE=1
EXPOSE 5181
ENTRYPOINT ["python", "-m", "querypilot_agent.server"]
