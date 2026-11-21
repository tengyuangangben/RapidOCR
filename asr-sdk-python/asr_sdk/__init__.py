# 文件名: __init__.py
# 作 者: AI自动生成
# 创建时间: 2026-08-05
# 功能描述: 模联（ModLink）Python SDK 包入口，导出核心客户端与数据结构
# 作用域: asr-platform/sdk/asr-sdk-python 模块
# 依赖关系: 依赖 client 模块
"""模联（ModLink）Python SDK：统一对接语音转写、语音合成、文本向量化与图像处理生成。

覆盖模态：ASR 同步/异步转写、流式 ASR、TTS 合成、文本向量化（embeddings）、
图像处理（抠图/消除/修复/超分）、文生图、图生图与指令编辑、文本翻译、LLM 对话。
"""

from .client import (
    AsrApiError,
    AsrClient,
    ChatResult,
    EmbeddingResult,
    ImageResult,
    Segment,
    TaskStatus,
    TranscriptionResult,
    TranslateResult,
)

__all__ = [
    "AsrClient",
    "AsrApiError",
    "TranscriptionResult",
    "Segment",
    "TaskStatus",
    "EmbeddingResult",
    "ImageResult",
    "TranslateResult",
    "ChatResult",
]
__version__ = "1.3.2"