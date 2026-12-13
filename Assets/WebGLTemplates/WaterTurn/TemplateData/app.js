(function () {
  "use strict";

  var cfg = window.WATERTURN_CONFIG || {};
  var mobileGate = document.getElementById("wt-mobile-gate");
  var stage = document.getElementById("wt-stage");
  var canvas = document.getElementById("unity-canvas");
  var overlay = document.getElementById("wt-overlay");
  var loader = document.getElementById("wt-loader");
  var progressFill = document.getElementById("wt-progress-fill");
  var progressTrack = loader ? loader.querySelector(".wt-progress-track") : null;
  var errorBlock = document.getElementById("wt-error-block");
  var errorText = document.getElementById("wt-error-text");
  var retryBtn = document.getElementById("wt-retry-btn");
  var copyBtn = document.getElementById("wt-copy-link");
  var copyFeedback = document.getElementById("wt-copy-feedback");
  var forceDesktopBtn = document.getElementById("wt-force-desktop");

  var bootStarted = false;
  var unityReady = false;
  var audioUnlocked = false;

  function isLikelyMobile() {
    var ua = navigator.userAgent || "";
    if (/Android|iPhone|iPad|iPod|HarmonyOS|Mobile|MicroMessenger/i.test(ua)) {
      if (!/Macintosh/i.test(ua)) return true;
    }
    var coarse = window.matchMedia && window.matchMedia("(pointer: coarse)").matches;
    return coarse && Math.min(window.innerWidth, window.innerHeight) < 820;
  }

  function isFullscreen() {
    return !!(document.fullscreenElement || document.webkitFullscreenElement);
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

  function unlockAudioOnFirstGesture() {
    if (audioUnlocked) return;
    audioUnlocked = true;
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
    if (canvas && unityReady) canvas.focus();
  }

  window.addEventListener("pointerdown", unlockAudioOnFirstGesture, { once: true });
  window.addEventListener("keydown", unlockAudioOnFirstGesture, { once: true });

  function setProgress(ratio) {
    var pct = Math.max(0, Math.min(100, Math.round(ratio * 100)));
    if (progressFill) progressFill.style.width = pct + "%";
    if (progressTrack) progressTrack.setAttribute("aria-valuenow", String(pct));
  }

  function showLoadError(message) {
    if (loader) loader.hidden = true;
    if (errorBlock) errorBlock.hidden = false;
    if (errorText) {
      errorText.textContent = "加载遇到问题：" + message + "（请使用新版 Chrome / Edge / Safari 刷新重试）";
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
        .then(function () {
          unityReady = true;
          setProgress(1);
          if (overlay) overlay.classList.add("is-hidden");
          if (canvas) canvas.focus();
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
      if (unityReady && ["ArrowUp", "ArrowDown", "ArrowLeft", "ArrowRight", "Space", " "].indexOf(e.key) >= 0) {
        e.preventDefault();
      }
    },
    { passive: false }
  );

  if (retryBtn) retryBtn.addEventListener("click", function () { window.location.reload(); });
  if (canvas) {
    canvas.addEventListener("mousedown", function () {
      canvas.focus();
    });
  }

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
      if (stage) stage.hidden = false;
      bootUnity();
    });
  }

  if (isLikelyMobile()) {
    if (stage) stage.hidden = true;
    if (mobileGate) mobileGate.hidden = false;
  } else {
    if (mobileGate) mobileGate.hidden = true;
    if (stage) stage.hidden = false;
    bootUnity();
  }
})();
