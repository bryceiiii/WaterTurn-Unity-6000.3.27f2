(function () {
  "use strict";

  var cfg = window.WATERTURN_CONFIG || {};
  var mobileGate = document.getElementById("wt-mobile-gate");
  var shell = document.getElementById("wt-shell");
  var stage = document.getElementById("wt-stage");
  var canvas = document.getElementById("unity-canvas");
  var overlay = document.getElementById("wt-overlay");
  var progressBlock = document.getElementById("wt-progress-block");
  var progressFill = document.getElementById("wt-progress-fill");
  var progressTrack = progressBlock ? progressBlock.querySelector(".wt-progress-track") : null;
  var progressPct = document.getElementById("wt-progress-pct");
  var statusText = document.getElementById("wt-status-text");
  var enterBlock = document.getElementById("wt-enter-block");
  var enterBtn = document.getElementById("wt-enter-btn");
  var errorBlock = document.getElementById("wt-error-block");
  var errorText = document.getElementById("wt-error-text");
  var retryBtn = document.getElementById("wt-retry-btn");
  var fullscreenBtn = document.getElementById("wt-fullscreen-btn");
  var fsExitPill = document.getElementById("wt-fs-exit-pill");
  var reviewerBadge = document.getElementById("wt-reviewer-badge");
  var copyBtn = document.getElementById("wt-copy-link");
  var copyFeedback = document.getElementById("wt-copy-feedback");
  var forceDesktopBtn = document.getElementById("wt-force-desktop");

  var unityInstance = null;
  var bootStarted = false;
  var enteredGame = false;

  function isLikelyMobile() {
    var ua = navigator.userAgent || "";
    if (/Android|iPhone|iPad|iPod|HarmonyOS|Mobile|MicroMessenger/i.test(ua)) {
      if (!/Macintosh/i.test(ua)) return true;
    }
    var coarse = window.matchMedia && window.matchMedia("(pointer: coarse)").matches;
    return coarse && Math.min(window.innerWidth, window.innerHeight) < 820;
  }

  function hasUrlFlag(name) {
    try {
      var params = new URLSearchParams(window.location.search);
      var val = params.get(name);
      if (val !== null) {
        return !/^(0|false|off)$/i.test(val.trim());
      }
    } catch (_) {}
    var hash = (window.location.hash || "").toLowerCase();
    return hash.indexOf(name.toLowerCase() + "=1") >= 0;
  }

  function setReviewerBadge(active) {
    if (!reviewerBadge) return;
    reviewerBadge.hidden = !active;
  }

  window.waterTurnSetReviewerBadge = setReviewerBadge;

  function isFullscreen() {
    return !!(document.fullscreenElement || document.webkitFullscreenElement);
  }

  function syncFullscreenUi() {
    var fs = isFullscreen();
    if (fullscreenBtn) fullscreenBtn.textContent = fs ? "退出全屏" : "全屏展示";
    if (fsExitPill) fsExitPill.hidden = !fs;
  }

  function toggleFullscreen() {
    if (!isFullscreen()) {
      var target = stage || document.documentElement;
      var req = target.requestFullscreen || target.webkitRequestFullscreen;
      if (req) {
        try {
          var p = req.call(target);
          if (p && typeof p.catch === "function") p.catch(function () {});
        } catch (_) {}
      }
    } else {
      var exit = document.exitFullscreen || document.webkitExitFullscreen;
      if (exit) {
        try {
          var ep = exit.call(document);
          if (ep && typeof ep.catch === "function") ep.catch(function () {});
        } catch (_) {}
      }
    }
  }

  window.waterTurnToggleFullscreen = toggleFullscreen;

  function unlockAudioAndEnter() {
    if (enteredGame) return;
    enteredGame = true;

    try {
      var AudioCtx = window.AudioContext || window.webkitAudioContext;
      if (AudioCtx) {
        var ctx = new AudioCtx();
        if (ctx.state === "suspended") ctx.resume().catch(function () {});
        setTimeout(function () {
          if (ctx && typeof ctx.close === "function") ctx.close().catch(function () {});
        }, 300);
      }
    } catch (_) {}

    if (overlay) overlay.classList.add("is-hidden");
    if (canvas) {
      canvas.focus();
      // Dispatch a synthetic pointerdown on the canvas inside this real user gesture
      // so Unity's WEBAudio resume listener unlocks immediately.
      try {
        canvas.dispatchEvent(new MouseEvent("pointerdown", { bubbles: true, cancelable: true }));
      } catch (_) {}
    }
  }

  function setProgress(ratio) {
    var pct = Math.max(0, Math.min(100, Math.round(ratio * 100)));
    if (progressFill) progressFill.style.width = pct + "%";
    if (progressTrack) progressTrack.setAttribute("aria-valuenow", String(pct));
    if (progressPct) progressPct.textContent = pct + "%";
    if (statusText) {
      if (pct < 35) statusText.textContent = "正在汇聚潮汐资源…";
      else if (pct < 80) statusText.textContent = "正在构建海底海殿…";
      else if (pct < 100) statusText.textContent = "正在启动水韵引擎…";
      else statusText.textContent = "加载完成";
    }
  }

  function showLoadError(message) {
    if (progressBlock) progressBlock.hidden = true;
    if (enterBlock) enterBlock.hidden = true;
    if (errorBlock) errorBlock.hidden = false;
    if (errorText) {
      errorText.textContent = "游戏加载遇到问题：" + message + "（请确认使用新版 Chrome / Edge / Safari 浏览器，并刷新重试）";
    }
  }

  function checkWebGLSupport() {
    try {
      var testCanvas = document.createElement("canvas");
      return !!(testCanvas.getContext("webgl2") || testCanvas.getContext("webgl"));
    } catch (_) {
      return false;
    }
  }

  function bootUnity() {
    if (bootStarted) return;
    bootStarted = true;

    if (!checkWebGLSupport()) {
      showLoadError("当前浏览器未启用 WebGL 硬件加速");
      return;
    }

    var script = document.createElement("script");
    script.src = cfg.loaderUrl;
    script.onload = function () {
      if (typeof window.createUnityInstance !== "function") {
        showLoadError("Unity 启动脚本未就绪");
        return;
      }
      window
        .createUnityInstance(canvas, cfg.unityConfig, function (progress) {
          setProgress(progress);
        })
        .then(function (instance) {
          unityInstance = instance;
          setProgress(1);
          if (progressBlock) progressBlock.hidden = true;
          if (enterBlock) enterBlock.hidden = false;
          if (enterBtn) enterBtn.focus();
        })
        .catch(function (err) {
          showLoadError(err && err.message ? err.message : String(err));
        });
    };
    script.onerror = function () {
      showLoadError("无法下载启动脚本（" + cfg.loaderUrl + "）");
    };
    document.body.appendChild(script);
  }

  // Prevent browser page scrolling when pressing Space or Arrow keys during play
  window.addEventListener(
    "keydown",
    function (e) {
      if (!enteredGame && enterBlock && !enterBlock.hidden) {
        if (e.key === "Enter" || e.key === " ") {
          e.preventDefault();
          unlockAudioAndEnter();
          return;
        }
      }
      if (enteredGame && ["ArrowUp", "ArrowDown", "ArrowLeft", "ArrowRight", "Space", " "].indexOf(e.key) >= 0) {
        e.preventDefault();
      }
    },
    { passive: false }
  );

  if (enterBtn) enterBtn.addEventListener("click", unlockAudioAndEnter);
  if (retryBtn) retryBtn.addEventListener("click", function () { window.location.reload(); });
  if (fullscreenBtn) fullscreenBtn.addEventListener("click", toggleFullscreen);
  if (fsExitPill) fsExitPill.addEventListener("click", toggleFullscreen);
  if (canvas) {
    canvas.addEventListener("mousedown", function () {
      canvas.focus();
    });
  }

  document.addEventListener("fullscreenchange", syncFullscreenUi);
  document.addEventListener("webkitfullscreenchange", syncFullscreenUi);
  syncFullscreenUi();

  setReviewerBadge(hasUrlFlag("review") || hasUrlFlag("reviewer"));

  if (copyBtn) {
    copyBtn.addEventListener("click", function () {
      var url = window.location.href;
      if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard
          .writeText(url)
          .then(function () {
            if (copyFeedback) copyFeedback.textContent = "已复制链接，请在电脑浏览器粘贴打开";
          })
          .catch(function () {
            if (copyFeedback) copyFeedback.textContent = "请手动复制浏览器地址栏链接";
          });
      } else {
        if (copyFeedback) copyFeedback.textContent = "请手动复制浏览器地址栏链接";
      }
    });
  }

  if (forceDesktopBtn) {
    forceDesktopBtn.addEventListener("click", function () {
      if (mobileGate) mobileGate.hidden = true;
      if (shell) shell.hidden = false;
      bootUnity();
    });
  }

  if (isLikelyMobile() && !hasUrlFlag("desktop")) {
    if (shell) shell.hidden = true;
    if (mobileGate) mobileGate.hidden = false;
  } else {
    if (mobileGate) mobileGate.hidden = true;
    if (shell) shell.hidden = false;
    bootUnity();
  }
})();
