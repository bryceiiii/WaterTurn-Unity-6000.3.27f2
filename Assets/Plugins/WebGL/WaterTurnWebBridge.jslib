mergeInto(LibraryManager.library, {
  WaterTurn_ToggleFullscreen: function () {
    if (typeof window.waterTurnToggleFullscreen === "function") {
      window.waterTurnToggleFullscreen();
      return;
    }
    var doc = document;
    var el = doc.getElementById("wt-stage") || doc.documentElement;
    if (!doc.fullscreenElement && !doc.webkitFullscreenElement) {
      if (el.requestFullscreen) el.requestFullscreen();
      else if (el.webkitRequestFullscreen) el.webkitRequestFullscreen();
    } else {
      if (doc.exitFullscreen) doc.exitFullscreen();
      else if (doc.webkitExitFullscreen) doc.webkitExitFullscreen();
    }
  },
  WaterTurn_IsFullscreen: function () {
    return (document.fullscreenElement || document.webkitFullscreenElement) ? 1 : 0;
  },
  WaterTurn_SetReviewerBadge: function (active) {
    if (typeof window.waterTurnSetReviewerBadge === "function") {
      window.waterTurnSetReviewerBadge(active !== 0);
    }
  }
});
