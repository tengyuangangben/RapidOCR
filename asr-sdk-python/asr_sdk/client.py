# 文件名: client.py
# 作 者: AI自动生成
# 创建时间: 2026-08-05
# 功能描述: 模联（ModLink）Python SDK 核心客户端，封装同步转写、异步任务提交与轮询、
#           流式转写、TTS 语音合成、文本向量化、热词库管理等网关接口
# 作用域: asr-platform/sdk/asr-sdk-python 模块
# 依赖关系: 依赖 requests；对接 asr-gateway 统一API
"""模联（ModLink）Python SDK：几行代码即可完成私有化语音与向量能力对接。

覆盖模态：ASR 同步/异步转写、WebSocket 流式转写、TTS 语音合成、文本向量化。

快速开始：
    from asr_sdk import AsrClient
    client = AsrClient("http://服务器IP:8100", api_key="你的Key")

    # 语音转写
    result = client.transcribe("录音.wav", model="funasr", diarization=True)
    print(result.text)

    # 文本向量化（Matryoshka 变长维度 32~2560）
    vectors = client.embed(["文本一", "文本二"], dimensions=1024).embeddings
    print(len(vectors[0]))  # 1024
"""

import time
from dataclasses import dataclass, field
from typing import Iterator, List, Optional, Union

import requests


@dataclass
class Segment:
    """中文注释：转写分段结果。"""

    start: float
    end: float
    text: str
    speaker: Optional[str] = None
    confidence: Optional[float] = None


@dataclass
class TranscriptionResult:
    """中文注释：转写结果，text为完整文本，segments为带时间戳与说话人标签的分段。"""

    text: str
    segments: List[Segment] = field(default_factory=list)
    language: Optional[str] = None
    model: Optional[str] = None
    duration_seconds: Optional[float] = None
    processing_seconds: Optional[float] = None


@dataclass
class TaskStatus:
    """中文注释：异步任务状态。"""

    task_id: str
    status: str  # 中文注释：queued/processing/completed/failed
    model: str
    result: Optional[TranscriptionResult] = None
    error: Optional[str] = None

    @property
    def finished(self) -> bool:
        """中文注释：任务是否已结束（成功或失败）。"""
        return self.status in ("completed", "failed")


@dataclass
class EmbeddingResult:
    """中文注释：文本向量化结果。

    embeddings 按请求 input 的**原始顺序**排列——批量调用时依赖这个顺序
    把向量对回各自的文本，故不可依赖服务端返回顺序之外的任何假设。
    """

    embeddings: List[List[float]]
    usage: dict = field(default_factory=dict)
    model: Optional[str] = None


@dataclass
class TranslateResult:
    """中文注释：翻译结果（对应 POST /v1/translate）。

    translations 按请求 input 的**原始顺序**排列——批量调用时靠它
    把译文对回各自的原文，故不要依赖服务端返回顺序之外的任何假设。
    """

    translations: List[str]
    usage: dict = field(default_factory=dict)
    model: Optional[str] = None
    source_lang: Optional[str] = None
    target_lang: Optional[str] = None
    credits: int = 0

    @property
    def dimensions(self) -> int:
        """中文注释：首条向量的维度；空结果返回 0。"""
        return len(self.embeddings[0]) if self.embeddings else 0


@dataclass
class ChatResult:
    """中文注释：LLM 对话结果（对应 POST /v1/chat/completions）。

    content 是助手完整回复文本；usage 里的 token 数是**计费依据**
    （llm_token 口径：输入+输出合计，每千 token 1 单位）。
    credits 为本次实际扣除的积分，由平台回传。

    tool_calls：模型请求调用的工具列表（OpenAI 格式）。
    **非空说明模型在「要求你执行函数」而不是直接回答**——
    此时 content 通常为空串，需要你执行工具后把结果作为
    `{"role":"tool","tool_call_id":tc["id"],"content":结果}` 追加进 messages 再发一轮。
    """

    content: str
    # 中文注释：思考内容（reasoning_content）。仅在开启思考模式时非空；
    #   它已计入 usage.completion_tokens，计费口径与普通输出相同。
    reasoning_content: str = ""
    model: Optional[str] = None
    finish_reason: Optional[str] = None
    usage: dict = field(default_factory=dict)
    credits: int = 0
    tool_calls: List[dict] = field(default_factory=list)


@dataclass
class ImageResult:
    """中文注释：图像处理/生成结果。

    image_bytes 是**输出**图片的原始字节，可直接写文件或塞进 HTTP 响应。
    width/height 是输出分辨率（不是输入）——超分任务两者差别很大，
    拿输入尺寸当输出尺寸会让调用方误判图片没生效。
    """

    image_bytes: bytes
    width: Optional[int] = None
    height: Optional[int] = None
    media_type: str = "image/png"
    model: Optional[str] = None
    task_type: Optional[str] = None
    credits: int = 0
    detail: dict = field(default_factory=dict)


class AsrApiError(Exception):
    """中文注释：网关返回非2xx状态时抛出的异常，携带HTTP状态码与错误详情。"""

    def __init__(self, status_code: int, message: str) -> None:
        super().__init__(f"[HTTP {status_code}] {message}")
        self.status_code = status_code
        self.message = message


def _parse_result(payload: dict) -> TranscriptionResult:
    """中文注释：将网关JSON响应解析为TranscriptionResult对象。"""
    segments = [
        Segment(
            start=float(s.get("start", 0.0)),
            end=float(s.get("end", 0.0)),
            text=s.get("text", ""),
            speaker=s.get("speaker"),
            confidence=s.get("confidence"),
        )
        for s in payload.get("segments", [])
    ]
    return TranscriptionResult(
        text=payload.get("text", ""),
        segments=segments,
        language=payload.get("language"),
        model=payload.get("model"),
        duration_seconds=payload.get("duration_seconds") or payload.get("duration"),
        processing_seconds=payload.get("processing_seconds"),
    )


class AsrClient:
    """中文注释：同步客户端，适合脚本、后端服务等阻塞式调用场景。"""

    def __init__(self, base_url: str, api_key: str = "", timeout: int = 7200) -> None:
        """中文注释：base_url为网关地址，如 http://192.168.1.10:8100。"""
        self._base_url = base_url.rstrip("/")
        self._timeout = timeout
        self._session = requests.Session()
        if api_key:
            self._session.headers["Authorization"] = f"Bearer {api_key}"

    def _check(self, response: requests.Response) -> dict:
        """中文注释：统一响应校验，非2xx抛出AsrApiError。"""
        if response.status_code >= 400:
            try:
                detail = response.json().get("detail", response.text)
            except ValueError:
                detail = response.text
            raise AsrApiError(response.status_code, str(detail))
        return response.json()

    def _check_bytes(self, response: requests.Response) -> bytes:
        """中文注释：字节流响应校验，用于TTS等返回音频的接口，非2xx抛出AsrApiError，成功返回原始字节。"""
        if response.status_code >= 400:
            try:
                detail = response.json().get("detail", response.text)
            except ValueError:
                detail = response.text
            raise AsrApiError(response.status_code, str(detail))
        return response.content

    def transcribe(
        self,
        audio: Union[str, bytes],
        model: str = "funasr",
        language: Optional[str] = None,
        diarization: bool = False,
        speaker_count: Optional[int] = None,
        hotwords: Optional[str] = None,
        filename: str = "audio.wav",
    ) -> TranscriptionResult:
        """中文注释：同步转写。audio支持本地文件路径或音频字节流。

        model可选：funasr（默认，支持说话人分离）、qwen3-asr、sensevoice、
        paraformer-bilingual、zipformer-bilingual（后两者为sherpa-onnx双语流式引擎，
        中英混合场景推荐，支持实时流式与整段转写，不支持热词与说话人分离）。
        """
        data = {"model": model, "diarization": str(diarization).lower()}
        if language:
            data["language"] = language
        if speaker_count:
            data["speaker_count"] = str(speaker_count)
        if hotwords:
            data["hotwords"] = hotwords

        if isinstance(audio, (bytes, bytearray)):
            files = {"file": (filename, bytes(audio))}
        else:
            files = {"file": (filename, open(audio, "rb"))}
        try:
            response = self._session.post(
                f"{self._base_url}/v1/asr/transcribe", data=data, files=files, timeout=self._timeout
            )
        finally:
            if not isinstance(audio, (bytes, bytearray)):
                files["file"][1].close()
        return _parse_result(self._check(response))

    def submit_task(
        self,
        audio: Union[str, bytes],
        model: str = "funasr",
        language: Optional[str] = None,
        diarization: bool = False,
        speaker_count: Optional[int] = None,
        hotwords: Optional[str] = None,
        filename: str = "audio.wav",
    ) -> str:
        """中文注释：提交异步转写任务（长音频推荐），返回task_id。"""
        data = {"model": model, "diarization": str(diarization).lower()}
        if language:
            data["language"] = language
        if speaker_count:
            data["speaker_count"] = str(speaker_count)
        if hotwords:
            data["hotwords"] = hotwords

        if isinstance(audio, (bytes, bytearray)):
            files = {"file": (filename, bytes(audio))}
        else:
            files = {"file": (filename, open(audio, "rb"))}
        try:
            response = self._session.post(
                f"{self._base_url}/v1/asr/tasks", data=data, files=files, timeout=self._timeout
            )
        finally:
            if not isinstance(audio, (bytes, bytearray)):
                files["file"][1].close()
        return self._check(response)["task_id"]

    def get_task(self, task_id: str) -> TaskStatus:
        """中文注释：查询异步任务状态与结果。"""
        response = self._session.get(f"{self._base_url}/v1/asr/tasks/{task_id}", timeout=30)
        payload = self._check(response)
        result = _parse_result(payload["result"]) if payload.get("result") else None
        return TaskStatus(
            task_id=payload["task_id"],
            status=payload["status"],
            model=payload["model"],
            result=result,
            error=payload.get("error"),
        )

    def wait_task(self, task_id: str, poll_interval: float = 3.0, timeout: float = 14400.0) -> TaskStatus:
        """中文注释：阻塞轮询直到任务结束；默认最长等待4小时覆盖超长音频。"""
        deadline = time.time() + timeout
        while time.time() < deadline:
            status = self.get_task(task_id)
            if status.finished:
                return status
            time.sleep(poll_interval)
        raise TimeoutError(f"任务{task_id}在{timeout}秒内未完成")

    def transcribe_async_wait(self, audio: Union[str, bytes], **kwargs) -> TranscriptionResult:
        """中文注释：提交异步任务并阻塞等待结果的一体化便捷方法；失败时抛出异常。"""
        task_id = self.submit_task(audio, **kwargs)
        status = self.wait_task(task_id)
        if status.status == "failed":
            raise AsrApiError(500, status.error or "转写失败")
        return status.result

    def list_models(self) -> List[dict]:
        """中文注释：查询网关可用模型及各引擎就绪状态。"""
        response = self._session.get(f"{self._base_url}/v1/models", timeout=30)
        return self._check(response)["data"]

    def list_tts_voices(self, model: str = "fish-s2") -> List[str]:
        """中文注释：查询 TTS 引擎的预设音色标识列表。

        仅 fish-s2（FishAudio S2-Pro）支持；IndexTTS/CosyVoice 是纯克隆模型，
        调用会得到 400（AsrApiError），请改用 synthesize_clone 上传参考音频。

        返回的每个标识可直接作为 synthesize(voice=...) 的参数：
            voices = client.list_tts_voices("fish-s2")
            audio = client.synthesize("Hello", model="fish-s2", voice=voices[0])
        """
        response = self._session.get(
            f"{self._base_url}/v1/tts/voices", params={"model": model}, timeout=30
        )
        return self._check(response)["voices"]

    def embed(
        self,
        text: Union[str, List[str]],
        model: str = "qwen3-embedding",
        dimensions: Optional[int] = None,
        user: Optional[str] = None,
    ) -> EmbeddingResult:
        """中文注释：文本向量化（OpenAI 兼容，对应 POST /v1/embeddings）。

        参数：
            text: 单条字符串或字符串列表（批量）。
            model: 向量引擎标识，默认 qwen3-embedding。
            dimensions: 输出维度。缺省为模型原生维度（Qwen3-Embedding-4B 为 2560）；
                传小于等于原生维度的值会触发 Matryoshka 截断，32~2560 任意可用。
                降维显著降低用户的向量存储成本，但会损失一定检索精度——
                因此由调用方显式指定，本 SDK 不做静默降维。
            user: 调用方标识，仅透传记录，不参与计费。

        返回：
            EmbeddingResult（.embeddings 为按 input 顺序排列的向量列表，.usage 为计量信息）。

        异常：
            AsrApiError: 鉴权失败、模型未就绪、维度越界等（由网关返回）。
        """
        payload: dict = {"model": model, "input": text}
        if dimensions is not None:
            payload["dimensions"] = dimensions
        if user is not None:
            payload["user"] = user
        response = self._session.post(
            f"{self._base_url}/v1/embeddings", json=payload, timeout=120
        )
        data = self._check(response)
        return EmbeddingResult(
            embeddings=[item["embedding"] for item in data.get("data", [])],
            usage=data.get("usage") or {},
            model=data.get("model", model),
        )

    def embed_one(
        self,
        text: str,
        model: str = "qwen3-embedding",
        dimensions: Optional[int] = None,
        user: Optional[str] = None,
    ) -> List[float]:
        """中文注释：单条文本向化的便捷方法，直接返回向量列表。"""
        return self.embed(text, model=model, dimensions=dimensions, user=user).embeddings[0]

    # ==================== 文本翻译 ====================

    def translate(
        self,
        text: Union[str, List[str]],
        target_lang: str,
        source_lang: Optional[str] = None,
        model: str = "hymt2-translate",
        terminology: Optional[List[dict]] = None,
        style: Optional[str] = None,
        user_preferences: Optional[List[str]] = None,
        summary: bool = False,
        max_tokens: Optional[int] = None,
        temperature: Optional[float] = None,
        timeout: Optional[int] = None,
    ) -> TranslateResult:
        """中文注释：文本翻译（对应 POST /v1/translate）。

        模型 `hymt2-translate` = Hy-MT2-7B-FP8（Apache-2.0，可商用）。
        支持 33 种语言互译 + 5 种民族语言/方言。

        参数：
            text: 单条字符串或字符串列表（批量）。批量只消耗一次请求配额。
            target_lang: **必填**，目标语言全称，如「英语」「日语」。
                ⚠️ 用语言全称，不要用 zh/en 这类代码——那是接口的常见误解。
            source_lang: 源语言全称，如「中文」。**省略即自动识别**；
                官方推荐显式指定（自动识别在短句、口音重、专名混排时易判错）。
            terminology: 术语表 [{"src": "阿司匹林", "tgt": "Aspirin"}]。
                **专业场景强烈建议传入**——不锁术语会让同一术语在不同段落
                被译成不同说法。这是 Hy-MT2 相比通用大模型的核心优势。
            style: 风格要求，如「简洁精炼，每句不超过 15 字」「正式书面语」。
            user_preferences: 偏好列表，如「保留原文段落划分」「保留数字与单位不译」。
            summary: True 则只输出摘要而非完整译文。
            max_tokens: 输出上限，默认 4096。
            temperature: 采样温度，默认 0.1。**翻译建议保持低值**，
                调高会降低稳定性、可能改变措辞。
            timeout: 覆盖默认超时。批量多条或长文本时建议调大。

        返回：
            TranslateResult（translations 顺序与 text 一致）

        异常：
            AsrApiError: 400（语言名为空/术语表格式错/文本超长）、
                404（模型不存在）、402（积分不足）、429（超限流）、
                502/503（引擎不可达，**已自动退还积分**）

        示例：
            基础翻译::

                result = client.translate("今天天气很好", target_lang="英语")
                print(result.translations[0])

            带术语表与风格（专业场景推荐）::

                result = client.translate(
                    "该药每日三次，饭后服用",
                    target_lang="英语",
                    source_lang="中文",
                    terminology=[{"src": "该药", "tgt": "this medication"}],
                    style="正式书面语",
                )
        """
        payload: dict = {
            "model": model,
            "input": text,
            "target_lang": target_lang,
        }
        if source_lang:
            payload["source_lang"] = source_lang
        if terminology:
            payload["terminology"] = terminology
        if style:
            payload["style"] = style
        if user_preferences:
            payload["user_preferences"] = user_preferences
        if summary:
            payload["summary"] = True
        if max_tokens is not None:
            payload["max_tokens"] = max_tokens
        if temperature is not None:
            payload["temperature"] = temperature

        # 中文注释：默认超时 300 秒与网关一致；批量多条时调用方可自行覆盖。
        response = self._session.post(
            f"{self._base_url}/v1/translate",
            json=payload,
            timeout=timeout or self._translate_timeout(),
        )
        data = self._check(response)
        return TranslateResult(
            translations=[
                item.get("text", "") for item in data.get("data", [])
            ],
            usage=data.get("usage") or {},
            model=data.get("model", model),
            source_lang=data.get("source_lang"),
            target_lang=data.get("target_lang", target_lang),
            credits=int(data.get("credits") or 0),
        )

    def translate_one(
        self,
        text: str,
        target_lang: str,
        **kwargs,
    ) -> str:
        """中文注释：单条翻译的便捷方法，直接返回译文字符串。"""
        return self.translate(text, target_lang=target_lang, **kwargs).translations[0]

    def chat(
        self,
        messages: Union[str, List[dict]],
        model: str = "qwen3.8-27b",
        system_prompt: Optional[str] = None,
        temperature: Optional[float] = None,
        top_p: Optional[float] = None,
        max_tokens: Optional[int] = None,
        stop: Optional[Union[str, List[str]]] = None,
        tools: Optional[List[dict]] = None,
        tool_choice: Optional[Union[str, dict]] = None,
        enable_thinking: Optional[bool] = None,
        reasoning_effort: Optional[str] = None,
        timeout: Optional[int] = None,
    ) -> ChatResult:
        """中文注释：LLM 对话（对应 POST /v1/chat/completions）。

        默认模型 `qwen3.8-27b` = Qwen3.8-27B-AWQ-INT4（256K 上下文，Apache-2.0 可商用）：
        **原生多模态**（看图/看视频）+ **工具调用** + SSE 流式，内置 MTP 投机解码。
        另一个可选模型 `qwen3-coder-next`（Qwen3-Coder-Next-AWQ-4bit）与它
        **互斥占用 GPU0**，同一时刻只运行一个；调用未运行的那个返回 503。
        本平台端点**完全兼容 OpenAI 协议**，若你的项目已用 openai SDK，
        把 base_url 指到本平台即可，无需改代码。

        参数：
            messages: 传字符串时自动包成 [{"role":"user","content":...}]；
                传列表时按 OpenAI 格式原样发送（可含 system 角色）。
                多轮工具调用时，把 assistant 的 tool_calls 与 role=tool 的结果一并带上。
                **多模态**：content 传 OpenAI 数组即可，例如
                [{"type":"text","text":"这张图里有什么？"},
                 {"type":"image_url","image_url":{"url":"https://example.com/a.jpg"}}]；
                url 也支持 `data:image/jpeg;base64,...`。
            system_prompt: 便捷参数，等价于在 messages 头部插入一条 system 消息。
            temperature: 采样温度，官方推荐 0.7（代码生成建议 ≤1.0）。
            top_p: 核采样阈值，官方推荐 0.8；与 temperature 一般只调一个。
            max_tokens: 输出上限。**不传则由引擎决定**（生成到 EOS 或填满 256K 剩余上下文）；
                显式传值不得超过引擎上下文全长。
            stop: 停止序列，透传引擎。
            tools: OpenAI 格式工具定义列表，启用函数调用（function calling）：
                引擎侧解析器为 qwen3_xml，返回标准 tool_calls（不是原始 XML 文本）。
            tool_choice: auto / none / required，或 {"type":"function","function":{"name":"..."}}。
            enable_thinking: 思考模式开关（仅 qwen3.8-27b）：
                True 先输出思维链再回答，思维链在 ChatResult.reasoning_content；
                False / 不传 = 引擎默认（当前默认关闭，速度优先）。
            reasoning_effort: 思考强度（仅 qwen3.8-27b）：
                xhigh / medium / low 开启并指定强度；none / off / minimal 关闭；
                其他非空值（如 high）只开启、不指定强度。与 enable_thinking 同时传时以后者为准。

        工具调用示例：
            result = client.chat("北京天气？", tools=[{
                "type": "function",
                "function": {"name": "get_weather", "description": "查天气",
                             "parameters": {"type": "object",
                                            "properties": {"city": {"type": "string"}},
                                            "required": ["city"]}},
            }])
            if result.tool_calls:
                tc = result.tool_calls[0]
                args = json.loads(tc["function"]["arguments"])
                messages += [
                    {"role": "assistant", "content": result.content, "tool_calls": result.tool_calls},
                    {"role": "tool", "tool_call_id": tc["id"], "content": json.dumps(fetch(args["city"]))},
                ]
                result = client.chat(messages, tools=[...])   # 第二轮拿最终答案
        """
        if isinstance(messages, str):
            chat_messages: List[dict] = []
            if system_prompt:
                chat_messages.append({"role": "system", "content": system_prompt})
            chat_messages.append({"role": "user", "content": messages})
        else:
            chat_messages = list(messages)
            if system_prompt and not (chat_messages and chat_messages[0].get("role") == "system"):
                chat_messages.insert(0, {"role": "system", "content": system_prompt})

        body = {"model": model, "messages": chat_messages}
        # 中文注释：None 一律不传——传 null 与不传在 OpenAI 协议里语义不同，
        #   网关按「不传 = 用引擎默认」处理
        for name, value in (
            ("temperature", temperature),
            ("top_p", top_p),
            ("max_tokens", max_tokens),
            ("stop", stop),
            ("tools", tools),
            ("tool_choice", tool_choice),
        ):
            if value is not None:
                body[name] = value
        if enable_thinking is not None:
            # 中文注释：vLLM 原生字段，由 chat_template 读取；
            #   不传则用引擎默认值（27B 单元默认关闭思考）。
            body["chat_template_kwargs"] = {"enable_thinking": bool(enable_thinking)}
        if reasoning_effort is not None:
            # 中文注释：交给网关归一（它知道哪些档位可透传给模板），
            #   SDK 不复制一份映射逻辑，避免两处漂移。
            body["reasoning_effort"] = reasoning_effort

        response = self._session.post(
            f"{self._base_url}/v1/chat/completions",
            json=body,
            timeout=timeout or 600,
        )
        data = self._check(response)
        choices = data.get("choices") or [{}]
        return ChatResult(
            content=(choices[0].get("message") or {}).get("content") or "",
            reasoning_content=(choices[0].get("message") or {}).get("reasoning_content") or "",
            model=data.get("model"),
            finish_reason=choices[0].get("finish_reason"),
            usage=data.get("usage") or {},
            credits=int(data.get("credits") or 0),
            tool_calls=(choices[0].get("message") or {}).get("tool_calls") or [],
        )

    def stream_chat(
        self,
        messages: Union[str, List[dict]],
        model: str = "qwen3.8-27b",
        system_prompt: Optional[str] = None,
        temperature: Optional[float] = None,
        top_p: Optional[float] = None,
        max_tokens: Optional[int] = None,
        tools: Optional[List[dict]] = None,
        tool_choice: Optional[Union[str, dict]] = None,
        enable_thinking: Optional[bool] = None,
        timeout: Optional[int] = None,
    ):
        """中文注释：流式对话（SSE），**生成器**，逐段产出增量文本。

        用法：
            for piece in client.stream_chat("写一个快排"):
                print(piece, end="", flush=True)

        平台端点在流式下会强制注入 stream_options.include_usage，
        以便按 token 计费；本方法在流结束后不返回 usage——
        需要用量数据时请用非流式 chat()。

        ⚠️ **流式下本方法只产出 content 文本**：
        · 工具调用在流式里是分片下发的（`delta.tool_calls`），需要自己消费原始 SSE；
        · 思考模式下思维链是 `delta.reasoning_content` 分片，同样不产出——
          开启思考时本方法会先「静默」一段时间（模型在思考），再开始出正文。
        需要工具调用或思维链，请改用非流式 chat()（见 reasoning_content 字段）。
        """
        import json as _json

        if isinstance(messages, str):
            chat_messages: List[dict] = []
            if system_prompt:
                chat_messages.append({"role": "system", "content": system_prompt})
            chat_messages.append({"role": "user", "content": messages})
        else:
            chat_messages = list(messages)

        body = {
            "model": model,
            "messages": chat_messages,
            "stream": True,
        }
        for name, value in (
            ("temperature", temperature),
            ("top_p", top_p),
            ("max_tokens", max_tokens),
            ("tools", tools),
            ("tool_choice", tool_choice),
        ):
            if value is not None:
                body[name] = value
        if enable_thinking is not None:
            body["chat_template_kwargs"] = {"enable_thinking": bool(enable_thinking)}

        response = self._session.post(
            f"{self._base_url}/v1/chat/completions",
            json=body,
            timeout=timeout or 600,
            stream=True,
        )
        if response.status_code >= 400:
            self._check(response)
        for raw in response.iter_lines():
            if not raw:
                continue
            line = raw.decode("utf-8") if isinstance(raw, bytes) else raw
            if not line.startswith("data:"):
                continue
            data = line[len("data:"):].strip()
            if data == "[DONE]":
                return
            try:
                frame = _json.loads(data)
            except ValueError:
                continue
            for choice in frame.get("choices") or []:
                piece = (choice.get("delta") or {}).get("content")
                if piece:
                    yield piece

    def get_hotwords(self) -> str:
        """中文注释：获取当前默认医疗热词库内容。"""
        response = self._session.get(f"{self._base_url}/v1/asr/hotwords", timeout=30)
        return self._check(response)["content"]

    def update_hotwords(self, content: str) -> None:
        """中文注释：整体更新默认医疗热词库（换行或空格分隔的术语）。"""
        response = self._session.put(
            f"{self._base_url}/v1/asr/hotwords", json={"content": content}, timeout=30
        )
        self._check(response)

    # 中文注释：IndexTTS-2.5情感关键词到8维向量的映射
    # 维度顺序：[happy, angry, sad, afraid, disgusted, melancholic, surprised, calm]
    _EMOTION_MAP = {
        "happy": [1, 0, 0, 0, 0, 0, 0, 0],
        "angry": [0, 1, 0, 0, 0, 0, 0, 0],
        "sad": [0, 0, 1, 0, 0, 0, 0, 0],
        "afraid": [0, 0, 0, 1, 0, 0, 0, 0],
        "disgusted": [0, 0, 0, 0, 1, 0, 0, 0],
        "melancholic": [0, 0, 0, 0, 0, 1, 0, 0],
        "surprised": [0, 0, 0, 0, 0, 0, 1, 0],
        "calm": [0, 0, 0, 0, 0, 0, 0, 1],
    }

    def _emotion_to_vector(self, emotion: str) -> list:
        """中文注释：将情感关键词转为8维情感向量。

        支持的关键词：happy/angry/sad/afraid/disgusted/melancholic/surprised/calm。
        未知关键词抛出ValueError。
        """
        key = emotion.strip().lower()
        if key not in self._EMOTION_MAP:
            raise ValueError(
                f"未知情感关键词：{emotion}，支持：{list(self._EMOTION_MAP.keys())}"
            )
        return self._EMOTION_MAP[key]

    def synthesize(
        self,
        text: str,
        model: str = "cosyvoice",
        voice: Optional[str] = None,
        speed: float = 1.0,
        response_format: str = "wav",
        lang: Optional[str] = None,
        emotion: Optional[str] = None,
        emo_vector: Optional[list] = None,
    ) -> bytes:
        """中文注释：OpenAI兼容TTS语音合成，返回音频字节流。

        调用 POST /v1/audio/speech，使用JSON请求体，适合标准文本朗读场景。
        model可选：fish-s2（S2-Pro，推荐用于追求时延的多语朗读）、cosyvoice、indextts
        等网关已接入的TTS引擎；voice 对 fish-s2 是预设音色 id（见 list_tts_voices），
        对其他引擎是兼容字段。

        IndexTTS-2.5扩展参数（仅model=indextts时生效）：
        - lang：语言代码ZH/EN/JA/ES/AR，默认ZH
        - emotion：情感关键词（happy/angry/sad/afraid/disgusted/melancholic/surprised/calm），
          自动转为8维情感向量
        - emo_vector：8维情感向量列表如[0,0,0.8,0,0,0,0,0]，优先级高于emotion
        """
        import json as _json

        payload = {
            "model": model,
            "input": text,
            "speed": speed,
            "response_format": response_format,
        }
        if voice:
            payload["voice"] = voice
        # 中文注释：IndexTTS-2.5多语支持
        if lang:
            payload["lang"] = lang
        # 中文注释：情感控制——emo_vector优先，emotion次之
        if emo_vector:
            payload["emo_vector"] = _json.dumps(emo_vector)
        elif emotion:
            payload["emo_vector"] = _json.dumps(self._emotion_to_vector(emotion))

        response = self._session.post(
            f"{self._base_url}/v1/audio/speech", json=payload, timeout=self._timeout
        )
        return self._check_bytes(response)

    def synthesize_stream(
        self,
        text: str,
        model: str = "fish-s2",
        voice: Optional[str] = None,
        response_format: str = "wav",
    ) -> Iterator[bytes]:
        """中文注释：流式语音合成，逐块返回音频字节。

        调用 POST /v1/audio/speech（stream=true），仅 fish-s2（S2-Pro）支持；
        其他引擎会返回 400。返回值是字节迭代器，调用方需自行写入文件或播放器：

            with open("out.wav", "wb") as f:
                for chunk in client.synthesize_stream("Hello", voice="preset-anna"):
                    f.write(chunk)

        服务端返回的是带 RIFF 头的 WAV 分块：第一块含文件头，后续为 PCM。
        需要「边收边播」时请自行解析头；中断时直接跳出循环即可，底层连接会关闭。
        """
        payload = {
            "model": model,
            "input": text,
            "response_format": response_format,
            "stream": True,
        }
        if voice:
            payload["voice"] = voice

        # 中文注释：stream=True 让 requests 不预读响应体；非 2xx 时先关连接再报错，
        #   避免异常路径泄漏连接。
        response = self._session.post(
            f"{self._base_url}/v1/audio/speech",
            json=payload,
            stream=True,
            timeout=self._timeout,
        )
        if response.status_code >= 400:
            try:
                detail = response.json().get("detail", response.text)
            except ValueError:
                detail = response.text
            response.close()
            raise AsrApiError(response.status_code, str(detail))

        def _iter() -> Iterator[bytes]:
            try:
                for chunk in response.iter_content(chunk_size=8192):
                    if chunk:
                        yield chunk
            finally:
                response.close()

        return _iter()

    def synthesize_clone(
        self,
        text: str,
        prompt_audio: Union[str, bytes],
        model: str = "cosyvoice",
        voice: Optional[str] = None,
        speed: float = 1.0,
        prompt_text: Optional[str] = None,
        filename: str = "prompt.wav",
        lang: Optional[str] = None,
        emotion: Optional[str] = None,
        emo_vector: Optional[list] = None,
    ) -> bytes:
        """中文注释：扩展TTS语音克隆合成，返回音频字节流。

        调用 POST /v1/tts/synthesize，multipart表单上传参考音频。
        prompt_audio支持本地文件路径或音频字节流。

        CosyVoice2 与 IndexTTS-2.5 均为纯克隆模型，只有「参考音频→音色」一种模式，
        故不提供 mode 参数。

        IndexTTS-2.5扩展参数（仅model=indextts时生效）：
        - lang：语言代码ZH/EN/JA/ES/AR，默认ZH
        - emotion：情感关键词（happy/angry/sad/afraid/disgusted/melancholic/surprised/calm）
        - emo_vector：8维情感向量列表如[0,0,0.8,0,0,0,0,0]，优先级高于emotion
        """
        import json as _json

        data = {"text": text, "model": model, "speed": str(speed)}
        if voice:
            data["voice"] = voice
        if prompt_text:
            data["prompt_text"] = prompt_text
        # 中文注释：IndexTTS-2.5多语支持
        if lang:
            data["lang"] = lang
        # 中文注释：情感控制——emo_vector优先，emotion次之
        if emo_vector:
            data["emo_vector"] = _json.dumps(emo_vector)
        elif emotion:
            data["emo_vector"] = _json.dumps(self._emotion_to_vector(emotion))

        if isinstance(prompt_audio, (bytes, bytearray)):
            files = {"prompt_audio": (filename, bytes(prompt_audio))}
        else:
            files = {"prompt_audio": (filename, open(prompt_audio, "rb"))}
        try:
            response = self._session.post(
                f"{self._base_url}/v1/tts/synthesize", data=data, files=files, timeout=self._timeout
            )
        finally:
            if not isinstance(prompt_audio, (bytes, bytearray)):
                files["prompt_audio"][1].close()
        return self._check_bytes(response)

    # ==================== 图像处理与生成 ====================
    # 中文注释：这一段的方法都返回 ImageResult 或直接落盘，
    #   不像 TTS 那样返回裸 bytes——图像调用方几乎总要关心输出分辨率
    #   （超分 4 倍、生成 1024×1024 等），裸 bytes 得自己再解一遍头。

    def process_image(
        self,
        image: Union[str, bytes],
        model: str = "birefnet-matting",
        task_type: str = "remove_background",
        mask: Optional[Union[str, bytes]] = None,
        source_image: Optional[Union[str, bytes]] = None,
        weight_name: Optional[str] = None,
        options: Optional[dict] = None,
        output_path: Optional[str] = None,
        filename: str = "image.png",
        mask_filename: str = "mask.png",
        source_filename: str = "source.png",
    ) -> ImageResult:
        """中文注释：图像处理（抠图 / 涂抹消除 / 高清修复 / 人脸修复 / 换脸）。

        调用 POST /v1/images/process，multipart 表单。

        参数：
            image: 待处理图片，支持本地路径或字节流。
            model: birefnet-matting（抠图）/ lama-inpaint（消除）/
                realesrgan-upscale（修复）/ codeformer-restore（人脸修复）/
                inswapper-face-swap（换脸）。
                ⚠️ 后两个的许可证**禁止商用**，本平台当前**仅限内部测试**。
            task_type: remove_background / erase / upscale /
                face_restore / face_swap。**必须与 model 匹配**，不匹配返回 400。
            mask: 掩膜图，**仅 lama-inpaint 必需**。
                ⚠️ 白色区域为待消除、黑色为保留——与 OpenCV cv2.inpaint 约定相反。
            source_image: 源脸图，**仅 inswapper-face-swap 必需**（提供身份特征的那张）。
                此时 image 参数传的是**目标图**（被替换人脸的那张）。
            weight_name: 仅 birefnet-matting 使用。
                birefnet-general（默认，1024）/ birefnet-hr-matting（2048，更慢更精细）。
            options: 引擎专属参数 dict，会被序列化为 JSON 字符串。
                按 model 取以下键（**键名与引擎实测一致**）：
                  · realesrgan-upscale: {"outscale":2}
                    ⚠️ 引擎另有 `scale`（默认 4，模型固有倍率、不可改），改输出倍率只能用 outscale
                  · birefnet-matting: {"return_mask":true}
                  · codeformer-restore: {"fidelity":0.5, "only_center_face":0}
                    ⚠️ **无 upscale 参数**——引擎侧 UPSCALE 固定为 1
                  · inswapper-face-swap: {"paste_back":0.75, "gender":"auto"}
            output_path: 给定则把结果图写入该路径，同时仍返回 ImageResult。
            filename / mask_filename / source_filename: multipart 中的文件名字段。

        返回：
            ImageResult（image_bytes 为输出图片字节，width/height 为**输出**分辨率）。

        异常：
            AsrApiError: 400（参数不匹配/缺掩膜/缺源脸）、403（许可证限制商用）、
                404（模型不存在）、413（图片超限）、503（引擎未部署）。
        """
        import json as _json

        data = {"model": model, "task_type": task_type}
        if weight_name:
            data["weight_name"] = weight_name
        if options:
            data["options"] = _json.dumps(options, ensure_ascii=False)

        opened: list = []
        try:
            files: dict = {"file": self._as_file(image, filename, opened)}
            if mask is not None:
                # 中文注释：掩膜的字段名固定是 mask，与 file 分开。
                files["mask"] = self._as_file(mask, mask_filename, opened)
            if source_image is not None:
                # 中文注释：换脸的第二张图。字段名是 source_image（网关对外名），
                #   网关适配器会转成引擎侧的 source。
                files["source_image"] = self._as_file(source_image, source_filename, opened)
            response = self._session.post(
                f"{self._base_url}/v1/images/process",
                data=data,
                files=files,
                timeout=self._image_timeout(),
            )
        finally:
            for handle in opened:
                handle.close()

        return self._image_result(response, output_path, model, task_type)

    def generate_image(
        self,
        prompt: str,
        output_path: Optional[str] = None,
        model: str = "qwen-image-2.1",
        width: int = 1328,
        height: int = 1328,
        steps: Optional[int] = None,
        seed: Optional[int] = None,
        negative_prompt: Optional[str] = None,
    ) -> ImageResult:
        """中文注释：文生图。

        调用 POST /v1/images/generations。

        ⚠️ **编码方式：`application/x-www-form-urlencoded`（不是 multipart）**
        2026-10-04 从网关 `openapi.json` 实测确认。本方法因此用 `data=` 而非 `files=`。
        同一族的 `/v1/images/process` 与 `/v1/images/edits` 是 multipart（要传文件），
        两者编码方式**不同**，是既有设计而非 bug。

        参数：
            prompt: 提示词，支持中文，上限 2000 字符。
            model: **默认 `qwen-image-2.1`**（Qwen-Image-2.1，7B）——
                能力最强：中文提示词、版式文字、多主体构图、透明背景（RGBA）、
                最多 10 张参考图（本方法不传参考图，用 `edit_image`）。
                ⚠️ **许可证为 Qwen Research License，禁止商用**，
                   本平台当前**仅限内部测试**。若将来要对外提供服务，
                   需改用 `flux2-generate`（Apache-2.0）。
                `flux2-generate`（FLUX.2 klein 4B）是**快速档**：
                常驻、单次 11-13 秒，但不支持参考图、无透明背景。
            width / height: 须为 16 的倍数，范围 512–2048。非 16 倍数会被引擎向下对齐。
                默认 1328（qwen-image-2.1 的引擎默认尺寸）。
            steps: qwen-image-2.1 默认 30；flux2-generate 默认 4、上限 8。
            seed: 固定值可复现结果，便于回归对比。qwen21 默认 666、flux2 默认 -1。
            negative_prompt: 负向提示词，**仅 qwen-image-2.1 支持**。
            output_path: 给定则把结果图写入该路径。

        ⚠️ **耗时与冷启动**（实测 A800 80G，2026-10-04）：
            qwen-image-2.1  1024×1024 / 30 步 ≈ **41-51 秒**
            flux2-generate  1024×1024 / 4 步  ≈ **11-13 秒**
            且 8124 的 systemd 单元是 `static`（**不随开机自启**），
            服务器重启后首次调用要额外等「systemd 拉起 + 权重加载」约 10-15 秒。

        ⚠️ **生成类模型互斥**：qwen-image-2.1（30.8G）/ flux2-generate（23G）
        同一时刻只允许一个在推理（合计 53.8G，叠加 GPU1 常驻 23.8G 已近 80G 上限）。
        并发调用会拿到 **429**，必须按 Retry-After 退避后重试，**不要立刻重试**。

        返回：
            ImageResult。
        """
        data = {"prompt": prompt, "model": model,
                "width": str(width), "height": str(height)}
        if steps is not None:
            data["steps"] = str(steps)
        if seed is not None:
            data["seed"] = str(seed)
        if negative_prompt:
            data["negative_prompt"] = negative_prompt

        # 中文注释：用 data= 走 urlencoded。**不要**改成 files=——
        #   2026-10-04 实测网关 /v1/images/generations 的 content-type 是
        #   application/x-www-form-urlencoded，用 files= 会得到 422。
        response = self._session.post(
            f"{self._base_url}/v1/images/generations",
            data=data,
            timeout=self._image_timeout(),
        )
        return self._image_result(response, output_path, model, "t2i")

    def edit_image(
        self,
        image: Union[str, bytes],
        prompt: str,
        output_path: Optional[str] = None,
        model: str = "qwen-image-2.1",
        reference_images: Optional[List[Union[str, bytes]]] = None,
        width: Optional[int] = None,
        height: Optional[int] = None,
        steps: Optional[int] = None,
        seed: Optional[int] = None,
        negative_prompt: Optional[str] = None,
        filename: str = "image.png",
    ) -> ImageResult:
        """中文注释：图生图与指令编辑（重绘 / 外扩 / 插入 / 风格迁移 / 换装）。

        调用 POST /v1/images/edits，multipart 表单。

        五种典型用法都走这一个方法：
            ① 局部重绘：原图 + 「把人脸换成猫」
            ② 外扩：把原图放在画布一角（调用方预处理）+「向四周扩展画面，延续原图背景」
            ③ 插入：reference_images 传物体图 + 「把参考图里的物体插入到场景图中」
            ④ 风格迁移：原图 + 「转成水彩画风格」
            ⑤ 换装：原图（人像）+ reference_images 传服装图 + 「把参考图里的服装穿到人物身上」

        参数：
            model: **默认 `qwen-image-2.1`**（能力最强，也是**唯一支持参考图**的）。
                切到 `flux2-generate`（快速档）时：
                ⚠️ 2026-10-04 实测其引擎侧 /edit **没有 reference 字段**，
                   网关会接受并转发但引擎**静默忽略**——
                   **看起来传了参考图、实际没生效，也不报错**。
            reference_images: 参考图列表，**最多 10 张，仅 qwen-image-2.1 真正生效**。
                ⚠️ 多张必须在 multipart 中用同一字段名 `reference` 重复多次——
                   用 dict 传会因键重复而**只保留最后一张**（本项目踩过）。
            width / height: **仅 qwen-image-2.1 支持**（默认 1328），
                flux2-generate 自动决定。
            steps: qwen-image-2.1 默认 30；flux2-generate 默认 4。
            seed: qwen-image-2.1 默认 666；flux2-generate 默认 -1。
            negative_prompt: **仅 qwen-image-2.1 支持**。
            其余同 generate_image。

        同样受生成类互斥与冷启动约束（见 generate_image 的说明）。
        """
        # 中文注释：参考图与模型不匹配时**主动报错**，而不是发出去让引擎静默忽略。
        #   静默忽略是最难查的一类问题：请求 200、返回图片、调用方以为生效了。
        if reference_images and model != "qwen-image-2.1":
            raise ValueError(
                f"{model} 不支持参考图（reference_images）。"
                "2026-10-04 实测：其引擎侧 /edit 没有 reference 字段，"
                "传了会被静默忽略。需要参考图/换装请用 model='qwen-image-2.1'。"
            )
        if reference_images and len(reference_images) > 10:
            raise ValueError(
                f"参考图最多 10 张，当前 {len(reference_images)} 张。"
            )
        data = {"prompt": prompt, "model": model}
        if width is not None:
            data["width"] = str(width)
        if height is not None:
            data["height"] = str(height)
        if steps is not None:
            data["steps"] = str(steps)
        if seed is not None:
            data["seed"] = str(seed)
        if negative_prompt:
            data["negative_prompt"] = negative_prompt

        opened: list = []
        try:
            # 中文注释：files 必须是 **list of tuples**，不能用 dict。
            #   requests 对 dict 形式的处理是 `to_key_val_list` 后逐项解析，
            #   同名键的多张图会挤在一个值里——而那个值若恰是 2 元素列表，
            #   会被误当成 `(filename, fileobj)` 二元组拆开，
            #   结果报「'tuple' object has no attribute 'translate'」。
            #   list 形式则是「一项一个字段」，同名即得多个 part，
            #   这正是 multipart 传多张参考图的正确姿势。
            files: list = [("file", self._as_file(image, filename, opened))]
            for index, item in enumerate(reference_images or []):
                files.append(
                    ("reference", self._as_file(item, f"reference{index}.png", opened))
                )
            response = self._session.post(
                f"{self._base_url}/v1/images/edits",
                data=data,
                files=files,
                timeout=self._image_timeout(),
            )
        finally:
            for handle in opened:
                handle.close()

        return self._image_result(response, output_path, model, "i2i")

    def _translate_timeout(self) -> int:
        """中文注释：翻译接口的超时。

        短文本翻译通常 1~10 秒，批量 32 条或长文本可能到 1~2 分钟。
        取构造时 timeout 与 300 中的较大者——不取较大者的话，
        用默认 timeout=7200 构造的客户端没问题，但用 timeout=60 构造的
        客户端会在正常批量翻译时被误判为超时。
        """
        return max(self._timeout, 300)

    def _image_timeout(self) -> int:
        """中文注释：图像接口的超时。

        图像推理比转写慢得多（实测 2048×2048 超分 30.6 s、
        20B 模型 1024×1024 文生图 71–79 s），且自愈重启期间会更久。
        故取构造时 timeout 与 1800 中的较大者——
        直接沿用默认 timeout 会在正常出图时被误判为超时。
        """
        return max(self._timeout, 1800)

    @staticmethod
    def _as_file(source: Union[str, bytes], filename: str, opened: list):
        """中文注释：把「路径或字节」统一成 requests 认识的文件元组。

        opened 用于登记由本方法打开的文件句柄，交给调用方在 finally 里关闭——
        直接把 open() 结果塞进 files 而不关闭，长跑会耗尽 fd。
        """
        if isinstance(source, (bytes, bytearray)):
            return (filename, bytes(source))
        handle = open(source, "rb")
        opened.append(handle)
        return (filename, handle)

    def _image_result(
        self,
        response: requests.Response,
        output_path: Optional[str],
        model: str,
        task_type: str,
    ) -> ImageResult:
        """中文注释：统一解析图像响应。

        默认 response_format=binary 时网关直接返回图片字节流，
        此时**没有分辨率元信息**——只能从图片头里自己解析。
        故这里用 Pillow 读一次；Pillow 未安装则退化为「元信息全空」，
        但不影响拿图（拿图本身不依赖 Pillow）。
        """
        content = self._check_bytes(response)
        if output_path:
            with open(output_path, "wb") as handle:
                handle.write(content)

        width = height = None
        media_type = response.headers.get("Content-Type", "image/png").split(";")[0].strip()
        try:
            import io

            from PIL import Image

            with Image.open(io.BytesIO(content)) as img:
                width, height = int(img.width), int(img.height)
                media_type = Image.MIME.get(img.format, media_type)
        except Exception:
            # 中文注释：拿不到尺寸不算失败——调用方要图是主需求，
            #   尺寸只是附加信息，故静默降级为空。
            pass

        return ImageResult(
            image_bytes=content,
            width=width,
            height=height,
            media_type=media_type,
            model=model,
            task_type=task_type,
        )

    def transcribe_openai(
        self,
        audio: Union[str, bytes],
        model: str = "funasr",
        language: Optional[str] = None,
        diarization: bool = False,
        speaker_count: Optional[int] = None,
        hotwords: Optional[str] = None,
        filename: str = "audio.wav",
    ) -> dict:
        """中文注释：OpenAI兼容转写接口，返回OpenAI格式结构。

        调用 POST /v1/audio/transcriptions，使用multipart表单上传音频（file字段），
        请求方式与transcribe一致，仅URL不同。返回原始dict（含text/language/
        duration/segments/model字段），不包装为TranscriptionResult对象，保持与
        OpenAI SDK响应格式兼容。兼容既有OpenAI SDK调用代码：任何使用openai
        Python库的应用将base_url指向本网关即可直接调用。
        """
        data = {"model": model, "diarization": str(diarization).lower()}
        if language:
            data["language"] = language
        if speaker_count:
            data["speaker_count"] = str(speaker_count)
        if hotwords:
            data["hotwords"] = hotwords

        if isinstance(audio, (bytes, bytearray)):
            files = {"file": (filename, bytes(audio))}
        else:
            files = {"file": (filename, open(audio, "rb"))}
        try:
            response = self._session.post(
                f"{self._base_url}/v1/audio/transcriptions",
                data=data,
                files=files,
                timeout=self._timeout,
            )
        finally:
            if not isinstance(audio, (bytes, bytearray)):
                files["file"][1].close()
        return self._check(response)

    async def stream_asr(
        self,
        audio_source,
        model: str = "funasr",
        hotwords: Optional[str] = None,
        chunk_size: tuple = (5, 10, 5),
        wav_name: str = "stream",
    ):
        """中文注释：流式ASR异步生成器，基于WebSocket的FunASR 2pass协议实时转写。

        调用 WS /v1/asr/stream?model=funasr|qwen3-asr。mode=2pass表示先用在线流式
        模型产出低延迟结果（2pass-online），段结束后用离线模型校正产出高精度结果
        （2pass-offline）。适合实时麦克风/流式音频场景。

        参数：
            audio_source: PCM音频块异步迭代器，每块建议长度为 chunk_size[1]*60ms
                （默认600ms），格式为16kHz/16bit/单声道PCM；迭代过程中也可产出
                dict类型控制帧（如 {"is_speaking": False}）透传给引擎。
            model: 模型名，funasr/qwen3-asr/paraformer-bilingual/zipformer-bilingual
                （双语引擎为sherpa-onnx流式，协议与FunASR 2pass一致，自动分段）。
            hotwords: 可选热词字符串，注入初始控制帧用于纠错。
            chunk_size: FunASR流式分块参数 [5,10,5]。
            wav_name: 控制帧中的音频标识。

        产出：引擎返回的JSON结果帧dict，含mode（2pass-online/2pass-offline）、
            wav_name、text等字段。text语义（FunASR 2pass协议约定）：
            - 2pass-online帧：增量文本（仅含新识别的字），显示时按追加方式拼接；
            - 2pass-offline帧：段最终校正文本（每帧一个完整段落），显示时逐段追加
              并清空当前online累积区。
        """
        import asyncio
        import json
        import websockets

        # 构造WS URL：将http(s)替换为ws(s)
        ws_url = self._base_url.replace("http://", "ws://").replace("https://", "wss://")
        ws_url = f"{ws_url}/v1/asr/stream?model={model}"

        # 透传鉴权头（requests.Session.headers 为 CaseInsensitiveDict，可直接取值）
        auth_value = self._session.headers.get("Authorization")
        connect_kwargs = {"max_size": None}
        if auth_value:
            connect_kwargs["additional_headers"] = [("Authorization", auth_value)]

        # 构造初始控制帧，hotwords非空时注入
        config = {
            "mode": "2pass",
            "chunk_size": list(chunk_size),
            "wav_name": wav_name,
        }
        if hotwords:
            config["hotwords"] = hotwords

        async with websockets.connect(ws_url, **connect_kwargs) as ws:
            # 先发JSON控制帧
            await ws.send(json.dumps(config, ensure_ascii=False))

            # 中文注释：并发收发——sender持续发送音频帧，receiver持续接收引擎返回，
            # 主循环从结果队列实时yield，实现真正的流式低延迟体验（非旧版"发完再收"）
            results_queue: asyncio.Queue = asyncio.Queue()

            async def _sender():
                """中文注释：发送任务——遍历音频源发送PCM/控制帧，结束后发is_speaking=false。"""
                try:
                    async for chunk in audio_source:
                        if isinstance(chunk, dict):
                            await ws.send(json.dumps(chunk, ensure_ascii=False))
                        else:
                            await ws.send(chunk)
                except asyncio.CancelledError:
                    raise
                finally:
                    # 中文注释：音频源耗尽后自动结束当前语音段，触发离线校正
                    try:
                        await ws.send(json.dumps({"is_speaking": False}, ensure_ascii=False))
                    except Exception:
                        pass

            async def _receiver():
                """中文注释：接收任务——持续读取引擎返回帧并放入队列，连接关闭时放None哨兵。"""
                try:
                    async for msg in ws:
                        await results_queue.put(json.loads(msg))
                except Exception:
                    pass
                finally:
                    await results_queue.put(None)

            sender_task = asyncio.create_task(_sender())
            receiver_task = asyncio.create_task(_receiver())

            try:
                # 中文注释：主循环——实时yield引擎返回帧，收到None哨兵时结束
                while True:
                    result = await results_queue.get()
                    if result is None:
                        break
                    yield result
            finally:
                # 中文注释：调用方取消迭代或receiver结束时，清理sender/receiver任务
                sender_task.cancel()
                receiver_task.cancel()
                for task in (sender_task, receiver_task):
                    try:
                        await task
                    except (asyncio.CancelledError, Exception):
                        pass

    def health(self) -> dict:
        """中文注释：网关与各引擎健康检查。"""
        response = self._session.get(f"{self._base_url}/health", timeout=10)
        return self._check(response)

    # ==================== 数字人（2026-11-13 第二阶段） ====================

    def digital_human_avatars(self) -> dict:
        """列出引擎已接入的数字人形象（avatar_id 清单）。

        中文注释：数据由引擎扫描 data/avatars/ 目录得到（60 秒缓存），
        运维按部署指南 §4.5 新增形象后自动出现在这里——调用方无需维护
        本地清单，可在用户端做成下拉框、或在 Agent 侧先查再选。
        """
        response = self._session.get(
            f"{self._base_url}/v1/digital-human/avatars",
            timeout=30,
        )
        return self._check(response)

    def digital_human_offer(self, sdp: str, avatar_id: str = "luoyiwen") -> dict:
        """建立数字人会话（SDP 信令透传）。

        中文注释：sdp 由前端 WebRTC 栈生成的 offer 文本；返回 dict 含
        session_id / sdp(answer) / ice_servers（TURN 配置，公网客户端必需）。
        媒体流由浏览器与引擎直连（ice_servers 填入 RTCPeerConnection），
        SDK 只负责 HTTP 信令。计费按会话时长，关闭/超时结算。
        """
        response = self._session.post(
            f"{self._base_url}/v1/digital-human/sessions/offer",
            json={"sdp": sdp, "type": "offer", "avatar_id": avatar_id},
            timeout=30,
        )
        return self._check(response)

    def digital_human_speak(self, session_id: str, text: str, lang: str = "ZH") -> dict:
        """文本驱动数字人说话（音色按形象自动克隆，无需指定声音）。"""
        response = self._session.post(
            f"{self._base_url}/v1/digital-human/sessions/{session_id}/speak",
            json={"text": text, "lang": lang},
            timeout=30,
        )
        return self._check(response)

    def digital_human_interrupt(self, session_id: str) -> dict:
        """打断当前说话（清空音频队列，数字人回到静默待机）。"""
        response = self._session.post(
            f"{self._base_url}/v1/digital-human/sessions/{session_id}/interrupt",
            timeout=30,
        )
        return self._check(response)

    def digital_human_status(self, session_id: str) -> dict:
        """查询会话状态（alive/duration_seconds，轮询即心跳保活）。"""
        response = self._session.get(
            f"{self._base_url}/v1/digital-human/sessions/{session_id}/status",
            timeout=30,
        )
        return self._check(response)

    def digital_human_close(self, session_id: str) -> dict:
        """关闭会话：打断 → 按时长结算 → 释放并发额度 → 删除服务端录像。"""
        response = self._session.delete(
            f"{self._base_url}/v1/digital-human/sessions/{session_id}",
            timeout=30,
        )
        return self._check(response)
