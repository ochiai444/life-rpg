"""Ursina 보조 함수."""

from __future__ import annotations

from ursina import destroy, invoke


def purge(entity, delay: float = 0) -> None:
    """Entity와 모든 자식 Entity를 지운다.

    Ursina의 destroy()는 자식 Entity를 scene.entities에서 빼지 않아서(설치된 8.3.0 기준),
    UI나 장면을 만들고 지울 때마다 등록 수가 늘어난다. 자식부터 하나씩 지운다.
    """
    if delay:
        invoke(purge, entity, delay=delay)
        return
    if entity is None:
        return
    for child in list(getattr(entity, "children", [])):
        purge(child)
    destroy(entity)
