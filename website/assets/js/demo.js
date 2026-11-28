// 文件名: demo.js
// 作 者: AI自动生成
// 创建时间: 2026-11-28
// 功能描述: 演示区驱动器。以「HTML 录屏」方式播放 RapidOCR 设置窗口的配置流程：
//           按章节推进鼠标指针、点击与界面状态，支持播放/暂停、进度拖动与章节跳转
// 作用域: RapidOCR 官网（website 目录）
// 依赖关系: 无（原生 JS，无外部框架）

(function () {
  "use strict";

  /**
   * 章节定义。每个章节包含：标题、字幕、时长、指针目标、点击目标与界面状态。
   * aim 为指针要移动到的元素选择器（缺省时用 click），click 为触发点击波纹的元素。
   * cursor 为指针兜底坐标（相对舞台百分比），state 为点击前的界面状态，
   * state2 为点击发生后的界面状态（未给出时等同于 state）。
   */
  const CHAPTERS = [
    {
      title: "打开托盘菜单",
      subtitle: "从系统托盘呼出 RapidOCR",
      duration: 4,
      aim: ".demo-tray__icons .is-app",
      click: ".demo-tray__icons .is-app",
      cursor: { x: 92, y: 92 },
      state: { menu: false, window: false, page: "general", theme: "light" },
      state2: { menu: true },
    },
    {
      title: "进入设置窗口",
      subtitle: "点击「设置」打开配置中心",
      duration: 4,
      aim: ".demo-menu span.is-hot",
      click: ".demo-menu span.is-hot",
      cursor: { x: 86, y: 70 },
      state: { menu: true, window: false, page: "general", theme: "light" },
      state2: { menu: false, window: true },
    },
    {
      title: "切换主题",
      subtitle: "跟随系统 / 浅色 / 深色即时生效",
      duration: 6,
      aim: ".demo-segment span[data-seg='2']",
      click: ".demo-segment span[data-seg='2']",
      cursor: { x: 66, y: 46 },
      state: { menu: false, window: true, page: "general", theme: "light", segment: 0 },
      state2: { theme: "dark", segment: 2 },
    },
    {
      title: "配置翻译平台",
      subtitle: "模联 / 百度 / 腾讯云自由切换",
      duration: 5,
      aim: ".demo-nav button[data-page='translation']",
      click: ".demo-nav button[data-page='translation']",
      cursor: { x: 22, y: 40 },
      state: { menu: false, window: true, page: "general", theme: "dark", segment: 2 },
      state2: { page: "translation" },
    },
    {
      title: "填写平台密钥",
      subtitle: "AppID 与密钥仅保存在本机",
      duration: 5,
      aim: ".demo-input[data-role='appid']",
      click: ".demo-input[data-role='appid']",
      cursor: { x: 56, y: 56 },
      state: { menu: false, window: true, page: "translation", theme: "dark" },
      state2: { typing: "2025010100000001" },
    },
    {
      title: "配置 AI 模型",
      subtitle: "OpenAI 兼容与 Anthropic 兼容接口",
      duration: 5,
      aim: ".demo-nav button[data-page='ai']",
      click: ".demo-nav button[data-page='ai']",
      cursor: { x: 22, y: 48 },
      state: { menu: false, window: true, page: "translation", theme: "dark" },
      state2: { page: "ai" },
    },
    {
      title: "统一管理快捷键",
      subtitle: "键侠专区集中配置全部热键",
      duration: 5,
      aim: ".demo-nav button[data-page='keys']",
      click: ".demo-nav button[data-page='keys']",
      cursor: { x: 22, y: 56 },
      state: { menu: false, window: true, page: "ai", theme: "dark" },
      state2: { page: "keys" },
    },
    {
      title: "查看 AI 气泡对话",
      subtitle: "流式输出，可随时停止生成",
      duration: 6,
      aim: ".demo-chat__stop",
      click: null,
      cursor: { x: 70, y: 22 },
      state: { menu: false, window: true, page: "keys", theme: "dark", chat: true },
    },
    {
      title: "保存并生效",
      subtitle: "所有配置立即写入本机 settings.json",
      duration: 6,
      aim: ".demo-btn.is-primary",
      click: ".demo-btn.is-primary",
      cursor: { x: 74, y: 84 },
      state: { menu: false, window: true, page: "keys", theme: "dark", chat: false },
      state2: { toast: true },
    },
  ];

  /** AI 对话窗口内的流式回复文本 */
  const CHAT_REPLY =
    "这段报错来自第 3 行的参数顺序，实际调用应当是 fetch(url, options)，" +
    "请检查 baseUrl 是否以斜杠结尾，并确认 API Key 已填写。";

  /** 各页面内容模板：与真实软件设置页保持同样的结构与配色 */
  const PAGES = {
    general: `
      <div class="demo-pane__title">通用设置</div>
      <div class="demo-pane__sub">快捷键、启动行为与整体外观</div>
      <div class="demo-card">
        <div class="demo-card__head">外观</div>
        <div class="demo-field">
          <label>主题</label>
          <div class="demo-segment">
            <span data-seg="0" class="is-on">跟随系统</span>
            <span data-seg="1">浅色</span>
            <span data-seg="2">深色</span>
          </div>
        </div>
      </div>
      <div class="demo-card">
        <div class="demo-card__head">缓存与启动</div>
        <div class="demo-check"><i class="is-on"></i>清理截图缓存</div>
        <div class="demo-check"><i class="is-on"></i>清理识别输出</div>
        <div class="demo-check"><i class="is-on"></i>显示桌面浮窗工具栏</div>
      </div>`,
    translation: `
      <div class="demo-pane__title">翻译服务</div>
      <div class="demo-pane__sub">选择平台并配置密钥，默认使用模联平台</div>
      <div class="demo-card">
        <div class="demo-card__head">服务提供方</div>
        <div class="demo-field">
          <label>平台</label>
          <div class="demo-input">百度翻译开放平台</div>
        </div>
      </div>
      <div class="demo-card">
        <div class="demo-card__head">连接参数</div>
        <div class="demo-field">
          <label>AppID</label>
          <div class="demo-input" data-role="appid"></div>
        </div>
        <div class="demo-field">
          <label>密钥</label>
          <div class="demo-input">••••••••••••••</div>
        </div>
      </div>`,
    ai: `
      <div class="demo-pane__title">AI 解释</div>
      <div class="demo-pane__sub">模型服务、上下文上限与系统提示词</div>
      <div class="demo-card">
        <div class="demo-card__head">模型服务</div>
        <div class="demo-field">
          <label>提供方</label>
          <div class="demo-input">模联平台（OpenAI 兼容）</div>
        </div>
        <div class="demo-field">
          <label>接口地址</label>
          <div class="demo-input">http://192.168.1.10:8100</div>
        </div>
        <div class="demo-field">
          <label>模型</label>
          <div class="demo-input">qwen3.8-27b</div>
        </div>
      </div>`,
    keys: `
      <div class="demo-pane__title">键侠专区</div>
      <div class="demo-pane__sub">所有功能的全局快捷键集中在这里</div>
      <div class="demo-card">
        <div class="demo-card__head">全局快捷键</div>
        <div class="demo-field"><label>OCR 识别</label><div class="demo-input"><span class="demo-key"><b>Ctrl</b><b>Shift</b><b>A</b></span></div></div>
        <div class="demo-field"><label>截图翻译</label><div class="demo-input"><span class="demo-key"><b>Ctrl</b><b>Shift</b><b>F</b></span></div></div>
        <div class="demo-field"><label>划词翻译</label><div class="demo-input"><span class="demo-key"><b>Ctrl</b><b>Shift</b><b>D</b></span></div></div>
        <div class="demo-field"><label>AI 解释</label><div class="demo-input"><span class="demo-key"><b>Ctrl</b><b>Shift</b><b>E</b></span></div></div>
      </div>`,
  };

  /** 章节时间轴 */
  const TIMELINE = [];
  let cursorTime = 0;
  CHAPTERS.forEach(function (chapter, index) {
    TIMELINE.push({
      chapter: chapter,
      index: index,
      start: cursorTime,
      end: cursorTime + chapter.duration,
    });
    cursorTime += chapter.duration;
  });

  const TOTAL = cursorTime;

  /** 演示画布的逻辑尺寸：固定 960×540，按舞台宽度等比缩放 */
  const CANVAS_WIDTH = 960;
  const CANVAS_HEIGHT = 540;

  const stage = document.querySelector("[data-demo-stage]");
  if (!stage) return;

  const screen = stage.querySelector(".demo-screen");
  const win = stage.querySelector("[data-demo-window]");
  const pane = stage.querySelector("[data-demo-pane]");
  const menu = stage.querySelector("[data-demo-menu]");
  const toast = stage.querySelector("[data-demo-toast]");
  const cursor = stage.querySelector("[data-demo-cursor]");
  const chat = stage.querySelector("[data-demo-chat]");
  const chatText = chat ? chat.querySelector('[data-role="chat-text"]') : null;
  const navButtons = Array.prototype.slice.call(stage.querySelectorAll(".demo-nav button"));
  const toggle = document.querySelector("[data-demo-toggle]");
  const bar = document.querySelector("[data-demo-bar]");
  const barFill = bar ? bar.querySelector("i") : null;
  const timeLabel = document.querySelector("[data-demo-time]");
  const captionTitle = document.querySelector("[data-demo-caption-title]");
  const chapterButtons = Array.prototype.slice.call(document.querySelectorAll("[data-demo-chapter]"));

  if (!toggle || !bar || !win || !pane || !menu || !toast || !cursor || !screen) return;

  let playing = false;
  let elapsed = 0;
  let lastStamp = 0;
  let rafId = 0;

  /** 指针锚点：进入新章节时记录当前位置，作为该章节运动的起点 */
  let pointerAnchor = { x: 0, y: 0 };
  let pointerAnchorIndex = -1;
  let pointerNow = null;

  /** 当前已渲染的设置页，用于判断是否需要重建页面内容 */
  let renderedPage = null;

  /** 依据时间找到当前章节 */
  function chapterAt(time) {
    for (let i = TIMELINE.length - 1; i >= 0; i--) {
      if (time >= TIMELINE[i].start) return TIMELINE[i];
    }
    return TIMELINE[0];
  }

  /** 数值裁剪到 [0,1] */
  function clamp01(value) {
    if (value < 0) return 0;
    if (value > 1) return 1;
    return value;
  }

  /** 按舞台宽度同步画布缩放比例，保证画面始终完整可见 */
  function applyScale() {
    const stageRect = stage.getBoundingClientRect();
    if (!stageRect.width) return;
    const scale = stageRect.width / CANVAS_WIDTH;
    screen.style.transform = "scale(" + scale.toFixed(4) + ")";
  }

  /**
   * 计算指针终点（画布逻辑坐标 960×540）：优先取目标元素的中心，
   * 元素尚未出现时退回章节预设的百分比坐标。
   */
  function resolveCursorTarget(chapter) {
    const fallback = {
      x: (chapter.cursor.x / 100) * CANVAS_WIDTH,
      y: (chapter.cursor.y / 100) * CANVAS_HEIGHT,
    };
    const selector = chapter.aim || chapter.click;
    if (!selector) return fallback;

    const element = stage.querySelector(selector);
    if (!element) return fallback;

    const canvasRect = screen.getBoundingClientRect();
    const elementRect = element.getBoundingClientRect();
    if (!elementRect.width || !elementRect.height || !canvasRect.width) return fallback;

    const scale = canvasRect.width / CANVAS_WIDTH;
    return {
      x: (elementRect.left + elementRect.width / 2 - canvasRect.left) / scale,
      y: (elementRect.top + elementRect.height / 2 - canvasRect.top) / scale,
    };
  }

  /** 应用指定时间点的完整界面状态 */
  function render(time) {
    const entry = chapterAt(time);
    const chapter = entry.chapter;
    const local = time - entry.start;
    const duration = Math.max(0.001, chapter.duration);

    // 点击发生在章节 45% 处，之前用 state，之后用 state2
    const actTime = duration * 0.45;
    const acted = local >= actTime;
    const state = Object.assign({}, chapter.state, acted ? chapter.state2 || {} : {});

    // 窗口显示与主题
    win.classList.toggle("is-open", Boolean(state.window));
    win.classList.toggle("is-dark", state.theme === "dark");
    menu.classList.toggle("is-open", Boolean(state.menu));

    // 页面内容：仅在切页时重建，避免打字等过程状态被重置
    if (state.page && renderedPage !== state.page) {
      renderedPage = state.page;
      pane.dataset.page = state.page;
      pane.innerHTML = PAGES[state.page] || "";
    }

    // 导航高亮
    navButtons.forEach(function (button) {
      button.classList.toggle("is-active", button.dataset.page === state.page);
    });

    // 主题分段器
    if (typeof state.segment === "number") {
      const segments = pane.querySelectorAll(".demo-segment span");
      segments.forEach(function (segment, index) {
        segment.classList.toggle("is-on", index === state.segment);
      });
    }

    // 输入框打字效果：点击后开始逐字输入
    const typingField = pane.querySelector('[data-role="appid"]');
    if (typingField) {
      if (state.typing) {
        const typingProgress = clamp01((local - actTime) / (duration * 0.5));
        const length = Math.round(state.typing.length * typingProgress);
        typingField.textContent = state.typing.slice(0, length);
        typingField.classList.add("is-typing");
        typingField.classList.toggle("is-focus", typingProgress < 1);
      } else {
        typingField.textContent = "";
        typingField.classList.remove("is-typing", "is-focus");
      }
    }

    // AI 对话浮层与流式文本
    if (chat) {
      chat.classList.toggle("is-open", Boolean(state.chat));
    }
    if (chatText) {
      if (state.chat) {
        const typingProgress = clamp01((local - duration * 0.25) / (duration * 0.6));
        const length = Math.round(CHAT_REPLY.length * typingProgress);
        chatText.textContent = CHAT_REPLY.slice(0, length);
        if (typingProgress < 1) {
          const caret = document.createElement("span");
          caret.className = "demo-bubble__caret";
          chatText.appendChild(caret);
        }
      } else {
        chatText.textContent = "";
      }
    }

    // 保存提示
    toast.classList.toggle("is-on", Boolean(state.toast));

    // 鼠标指针：章节切换时重设锚点，随后按缓动曲线移动到目标元素
    if (entry.index !== pointerAnchorIndex) {
      pointerAnchor = pointerNow
        ? { x: pointerNow.x, y: pointerNow.y }
        : { x: CANVAS_WIDTH * 0.5, y: CANVAS_HEIGHT * 0.55 };
      pointerAnchorIndex = entry.index;
    }
    const target = resolveCursorTarget(chapter);
    const moveProgress = clamp01(local / actTime);
    const eased = moveProgress * moveProgress * (3 - 2 * moveProgress);
    const x = pointerAnchor.x + (target.x - pointerAnchor.x) * eased;
    const y = pointerAnchor.y + (target.y - pointerAnchor.y) * eased;
    pointerNow = { x: x, y: y };
    cursor.style.transform = "translate(" + (x - 6).toFixed(1) + "px, " + (y - 6).toFixed(1) + "px)";

    // 点击动画：指针到位瞬间触发一次波纹
    if (chapter.click && acted && local - actTime < 0.6) {
      cursor.classList.add("is-click");
    } else {
      cursor.classList.remove("is-click");
    }

    // 字幕与章节列表
    if (captionTitle) captionTitle.textContent = chapter.subtitle;
    chapterButtons.forEach(function (button, index) {
      button.classList.toggle("is-active", index === entry.index);
    });

    // 进度条与时间
    const ratio = Math.min(1, time / TOTAL);
    if (barFill) barFill.style.width = (ratio * 100).toFixed(2) + "%";
    if (timeLabel) {
      timeLabel.textContent = formatTime(time) + " / " + formatTime(TOTAL);
    }
  }

  /** 秒数格式化为 mm:ss */
  function formatTime(value) {
    const total = Math.max(0, Math.floor(value));
    const minutes = String(Math.floor(total / 60)).padStart(2, "0");
    const seconds = String(total % 60).padStart(2, "0");
    return minutes + ":" + seconds;
  }

  /** 播放循环 */
  function tick(stamp) {
    if (!playing) return;
    if (!lastStamp) lastStamp = stamp;
    const delta = (stamp - lastStamp) / 1000;
    lastStamp = stamp;
    elapsed += delta;

    if (elapsed >= TOTAL) {
      elapsed = TOTAL;
      render(elapsed);
      pause();
      return;
    }

    render(elapsed);
    rafId = requestAnimationFrame(tick);
  }

  function play() {
    if (playing) return;
    if (elapsed >= TOTAL) elapsed = 0;
    playing = true;
    lastStamp = 0;
    toggle.innerHTML = '<svg viewBox="0 0 16 16"><rect x="3" y="2" width="3.5" height="12" rx="1"/><rect x="9.5" y="2" width="3.5" height="12" rx="1"/></svg>';
    rafId = requestAnimationFrame(tick);
  }

  function pause() {
    playing = false;
    cancelAnimationFrame(rafId);
    toggle.innerHTML = '<svg viewBox="0 0 16 16"><path d="M4 2.5l9 5.5-9 5.5z"/></svg>';
  }

  toggle.addEventListener("click", function () {
    if (playing) {
      pause();
    } else {
      play();
    }
  });

  bar.addEventListener("click", function (event) {
    const rect = bar.getBoundingClientRect();
    const ratio = (event.clientX - rect.left) / rect.width;
    elapsed = Math.min(TOTAL, Math.max(0, ratio * TOTAL));
    render(elapsed);
  });

  chapterButtons.forEach(function (button, index) {
    button.addEventListener("click", function () {
      elapsed = TIMELINE[index].start;
      render(elapsed);
      if (!playing) play();
    });
  });

  // 进入视口自动播放一次
  const observer = new IntersectionObserver(
    function (entries) {
      entries.forEach(function (entry) {
        if (entry.isIntersecting) {
          if (elapsed === 0) play();
          observer.disconnect();
        }
      });
    },
    { threshold: 0.4 }
  );
  observer.observe(stage);

  // 舞台尺寸变化时同步画布缩放
  if (typeof ResizeObserver !== "undefined") {
    new ResizeObserver(applyScale).observe(stage);
  }
  window.addEventListener("resize", applyScale);
  applyScale();

  render(0);
})();
