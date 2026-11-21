# 文件名: demo.py
# 作 者: AI自动生成
# 创建时间: 2026-08-05
# 功能描述: Python SDK完整调用示例，覆盖同步转写、说话人分离、异步长音频任务三种场景
# 作用域: asr-platform/sdk/asr-sdk-python 示例代码
# 依赖关系: 依赖 asr_sdk 包与已部署的ASR网关服务
"""SDK调用示例：使用前请修改下方网关地址与API Key。"""

from asr_sdk import AsrClient

# 中文注释：修改为实际部署的网关地址与密钥
BASE_URL = "http://192.168.1.10:8100"
API_KEY = "please-change-me-123456"


def demo_sync_transcribe() -> None:
    """中文注释：示例一——同步转写短音频（10分钟以内推荐）。"""
    client = AsrClient(BASE_URL, api_key=API_KEY)
    result = client.transcribe("门诊录音.mp3", model="funasr", diarization=True, speaker_count=2)
    print("完整文本：", result.text)
    # 中文注释：按说话人分段打印，适合整理问诊记录
    for seg in result.segments:
        print(f"[{seg.start:.1f}s-{seg.end:.1f}s] {seg.speaker or '未知'}: {seg.text}")


def demo_long_audio_task() -> None:
    """中文注释：示例二——异步任务处理3小时级长音频（MDT会诊录音）。"""
    client = AsrClient(BASE_URL, api_key=API_KEY)
    task_id = client.submit_task("会诊录音3小时.wav", model="funasr", diarization=True)
    print("任务已提交：", task_id)
    status = client.wait_task(task_id, poll_interval=5.0)
    if status.status == "completed":
        print("转写完成，文本长度：", len(status.result.text))
    else:
        print("转写失败：", status.error)


def demo_qwen3_asr() -> None:
    """中文注释：示例三——使用Qwen3-ASR引擎（需服务器vLLM已加载该模型）。"""
    client = AsrClient(BASE_URL, api_key=API_KEY)
    result = client.transcribe("病历录音.m4a", model="qwen3-asr")
    print(result.text)


if __name__ == "__main__":
    demo_sync_transcribe()
    # demo_long_audio_task()
    # demo_qwen3_asr()
