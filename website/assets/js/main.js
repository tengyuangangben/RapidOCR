// 文件名: main.js
// 作 者: AI自动生成
// 创建时间: 2026-11-28
// 功能描述: 宣发网站主脚本。负责导航高亮、滚动进场动画、问答折叠、
//           下载区系统识别与复制校验值等交互
// 作用域: RapidOCR 官网（website 目录）
// 依赖关系: 无（原生 JS）

(function () {
  "use strict";

  /* ---------- 滚动进场 ---------- */
  const revealTargets = document.querySelectorAll("[data-reveal]");
  if ("IntersectionObserver" in window) {
    const revealObserver = new IntersectionObserver(
      function (entries) {
        entries.forEach(function (entry) {
          if (!entry.isIntersecting) return;
          entry.target.classList.add("is-visible");
          revealObserver.unobserve(entry.target);
        });
      },
      { threshold: 0.12, rootMargin: "0px 0px -8% 0px" }
    );
    revealTargets.forEach(function (target, index) {
      target.style.transitionDelay = Math.min(index % 4, 3) * 70 + "ms";
      revealObserver.observe(target);
    });
  } else {
    revealTargets.forEach(function (target) {
      target.classList.add("is-visible");
    });
  }

  /* ---------- 导航高亮 ---------- */
  const navLinks = Array.prototype.slice.call(document.querySelectorAll(".site-nav a"));
  const sections = navLinks
    .map(function (link) {
      const id = link.getAttribute("href");
      if (!id || id.charAt(0) !== "#") return null;
      return { link: link, node: document.querySelector(id) };
    })
    .filter(Boolean);

  function updateNav() {
    const scrollY = window.scrollY + 120;
    let current = null;
    sections.forEach(function (item) {
      if (item.node && item.node.offsetTop <= scrollY) current = item;
    });
    sections.forEach(function (item) {
      item.link.classList.toggle("is-active", item === current);
    });
  }

  window.addEventListener("scroll", updateNav, { passive: true });
  updateNav();

  /* ---------- 问答折叠 ---------- */
  document.querySelectorAll(".faq__q").forEach(function (button) {
    button.addEventListener("click", function () {
      const item = button.closest(".faq__item");
      const panel = item.querySelector(".faq__a");
      const isOpen = item.classList.contains("is-open");

      document.querySelectorAll(".faq__item.is-open").forEach(function (openItem) {
        openItem.classList.remove("is-open");
        openItem.querySelector(".faq__a").style.maxHeight = "";
      });

      if (!isOpen) {
        item.classList.add("is-open");
        panel.style.maxHeight = panel.scrollHeight + "px";
      }
    });
  });

  /* ---------- 下载区平台识别 ---------- */
  const platformLabel = document.querySelector("[data-platform-label]");
  const platformValue = document.querySelector("[data-platform-value]");
  if (platformLabel && platformValue) {
    const ua = navigator.userAgent.toLowerCase();
    let platform = "Windows";
    if (ua.indexOf("mac os") >= 0) {
      platform = "macOS";
    } else if (ua.indexOf("android") >= 0) {
      platform = "Android";
    } else if (ua.indexOf("iphone") >= 0 || ua.indexOf("ipad") >= 0) {
      platform = "iOS";
    } else if (ua.indexOf("linux") >= 0) {
      platform = "Linux";
    }
    platformValue.textContent = platform;
    platformLabel.textContent = "已识别你的系统：" + platform;
  }

  /* ---------- 复制 SHA-256 ---------- */
  const copyButton = document.querySelector("[data-copy-hash]");
  if (copyButton) {
    copyButton.addEventListener("click", function () {
      const hash = copyButton.dataset.copyHash || "";
      const done = function () {
        const original = copyButton.textContent;
        copyButton.textContent = "已复制校验值";
        setTimeout(function () {
          copyButton.textContent = original;
        }, 1800);
      };

      if (navigator.clipboard && window.isSecureContext) {
        navigator.clipboard.writeText(hash).then(done, function () {});
        return;
      }

      const area = document.createElement("textarea");
      area.value = hash;
      area.style.position = "fixed";
      area.style.opacity = "0";
      document.body.appendChild(area);
      area.select();
      try {
        document.execCommand("copy");
        done();
      } catch (error) {
        /* 忽略复制失败，保持按钮原文 */
      }
      document.body.removeChild(area);
    });
  }
})();
