# AI manager service (FastAPI + LangGraph) and its MCP server; the same image runs both.
# Models (bge-m3, bge-reranker-v2-m3, about 4.5 GB) download on first start into the hf_cache volume, not the image.
FROM python:3.12-slim
ENV PYTHONDONTWRITEBYTECODE=1 PYTHONUNBUFFERED=1 PIP_NO_CACHE_DIR=1 HF_HOME=/models
WORKDIR /app
RUN pip install --index-url https://download.pytorch.org/whl/cpu torch
COPY pyproject.toml ./
COPY aimanager aimanager
RUN pip install . && useradd --system --uid 10001 app && mkdir -p /models /data && chown app /models /data
USER app
EXPOSE 8765 8766
CMD ["uvicorn", "aimanager.app:app", "--host", "0.0.0.0", "--port", "8765"]
