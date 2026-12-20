"""Qdrant collection holding one point per chunk with a named dense and a named sparse vector.

Payload carries doc, section path, source type and a content hash so re-indexing only touches changed chunks.
Without QDRANT_URL the embedded local store is used (no server needed for tests and the retrieval eval).
"""

from __future__ import annotations

import uuid
from dataclasses import dataclass
from pathlib import Path

from qdrant_client import QdrantClient, models

from aimanager.corpus.chunker import Chunk
from aimanager.retrieval.embedder import Embedder

DENSE = "dense"
SPARSE = "sparse"


@dataclass
class Hit:
    chunk_id: str
    score: float
    text: str
    doc: str
    section_path: str
    source_type: str


def make_client(url: str | None, path: Path | None) -> QdrantClient:
    if url:
        return QdrantClient(url=url, timeout=10)
    if path is None:
        return QdrantClient(location=":memory:")
    path.mkdir(parents=True, exist_ok=True)
    return QdrantClient(path=str(path))


def _point_id(chunk_id: str) -> str:
    return str(uuid.uuid5(uuid.NAMESPACE_URL, chunk_id))


class ChunkStore:
    def __init__(self, client: QdrantClient, collection: str, embedder: Embedder):
        self.client = client
        self.collection = collection
        self.embedder = embedder

    def ensure(self) -> None:
        if self.client.collection_exists(self.collection):
            return
        self.client.create_collection(
            self.collection,
            vectors_config={DENSE: models.VectorParams(size=self.embedder.dim, distance=models.Distance.COSINE)},
            sparse_vectors_config={SPARSE: models.SparseVectorParams(modifier=models.Modifier.IDF)},
        )

    def existing_hashes(self) -> dict[str, str]:
        out: dict[str, str] = {}
        offset = None
        while True:
            points, offset = self.client.scroll(
                self.collection, limit=256, offset=offset, with_payload=["chunk_id", "content_hash"]
            )
            for p in points:
                out[p.payload["chunk_id"]] = p.payload["content_hash"]
            if offset is None:
                return out

    def sync(self, chunks: list[Chunk]) -> dict[str, int]:
        """Upsert new or changed chunks, delete removed ones. Returns counts."""
        self.ensure()
        have = self.existing_hashes()
        want = {c.id: c for c in chunks}
        changed = [c for c in chunks if have.get(c.id) != c.content_hash]
        removed = [cid for cid in have if cid not in want]
        for i in range(0, len(changed), 16):
            batch = changed[i : i + 16]
            encoded = self.embedder.encode([c.text for c in batch])
            self.client.upsert(
                self.collection,
                points=[
                    models.PointStruct(
                        id=_point_id(c.id),
                        vector={
                            DENSE: e.dense,
                            SPARSE: models.SparseVector(indices=list(e.sparse.keys()), values=list(e.sparse.values())),
                        },
                        payload={
                            "chunk_id": c.id, "doc": c.doc, "section_path": c.section_path, "text": c.text,
                            "source_type": c.source_type, "content_hash": c.content_hash,
                        },
                    )
                    for c, e in zip(batch, encoded)
                ],
            )
        if removed:
            self.client.delete(
                self.collection, points_selector=models.PointIdsList(points=[_point_id(c) for c in removed])
            )
        return {"upserted": len(changed), "deleted": len(removed), "total": len(chunks)}

    def _hits(self, points) -> list[Hit]:
        return [
            Hit(p.payload["chunk_id"], float(p.score), p.payload["text"], p.payload["doc"],
                p.payload["section_path"], p.payload["source_type"])
            for p in points
        ]

    def dense(self, vector: list[float], limit: int) -> list[Hit]:
        res = self.client.query_points(self.collection, query=vector, using=DENSE, limit=limit, with_payload=True)
        return self._hits(res.points)

    def sparse(self, weights: dict[int, float], limit: int) -> list[Hit]:
        if not weights:
            return []
        res = self.client.query_points(
            self.collection,
            query=models.SparseVector(indices=list(weights.keys()), values=list(weights.values())),
            using=SPARSE, limit=limit, with_payload=True,
        )
        return self._hits(res.points)
