#!/usr/bin/env node
/**
 * Zero-dependency local HTTP preview server for WaterTurn WebGL builds.
 * Supports HTTP Range requests (for StreamingAssets/Video/opening.mp4) and WebGL MIME/encoding headers.
 *
 * Usage:
 *   node Tools/WebGL/preview-webgl.mjs
 *   node Tools/WebGL/preview-webgl.mjs --port 4173 --dir Builds/WebGL --review
 */

import http from "node:http";
import fs from "node:fs";
import path from "node:path";
import { exec } from "node:child_process";

const args = process.argv.slice(2);
function getArg(name, fallback) {
  const idx = args.indexOf(name);
  return idx >= 0 && args[idx + 1] ? args[idx + 1] : fallback;
}
const port = Number(getArg("--port", "4173")) || 4173;
const rootDir = path.resolve(process.cwd(), getArg("--dir", "Builds/WebGL"));
const openReview = args.includes("--review");
const noOpen = args.includes("--no-open");

if (!fs.existsSync(path.join(rootDir, "index.html"))) {
  console.error(`[preview-webgl] 未找到 ${path.join(rootDir, "index.html")}`);
  console.error("请先在 Unity 菜单执行：WaterTurn -> WebGL -> 2. 一键构建 WebGL 发布包");
  process.exit(1);
}

const MIME = {
  ".html": "text/html; charset=utf-8",
  ".js": "application/javascript; charset=utf-8",
  ".css": "text/css; charset=utf-8",
  ".json": "application/json; charset=utf-8",
  ".wasm": "application/wasm",
  ".png": "image/png",
  ".jpg": "image/jpeg",
  ".jpeg": "image/jpeg",
  ".svg": "image/svg+xml",
  ".ico": "image/x-icon",
  ".mp4": "video/mp4",
  ".webm": "video/webm",
  ".ogg": "audio/ogg",
  ".mp3": "audio/mpeg",
  ".wav": "audio/wav",
  ".unityweb": "application/octet-stream",
  ".data": "application/octet-stream",
  ".symbols": "application/octet-stream",
};

function resolveHeaders(filePath) {
  const headers = {};
  let logicalPath = filePath;
  if (filePath.endsWith(".br")) {
    headers["Content-Encoding"] = "br";
    logicalPath = filePath.slice(0, -3);
  } else if (filePath.endsWith(".gz")) {
    headers["Content-Encoding"] = "gzip";
    logicalPath = filePath.slice(0, -3);
  }
  const ext = path.extname(logicalPath).toLowerCase();
  headers["Content-Type"] = MIME[ext] || "application/octet-stream";
  headers["Cache-Control"] = "no-cache";
  return headers;
}

const server = http.createServer((req, res) => {
  const reqUrl = new URL(req.url || "/", `http://127.0.0.1:${port}`);
  let relPath = decodeURIComponent(reqUrl.pathname);
  if (relPath === "/") relPath = "/index.html";

  const fullPath = path.resolve(rootDir, "." + relPath);
  if (!fullPath.startsWith(rootDir)) {
    res.writeHead(403);
    res.end("Forbidden");
    return;
  }

  let stat;
  try {
    stat = fs.statSync(fullPath);
    if (stat.isDirectory()) {
      res.writeHead(403);
      res.end("Directory listing disabled");
      return;
    }
  } catch {
    res.writeHead(404);
    res.end("Not Found");
    return;
  }

  const headers = resolveHeaders(fullPath);
  const range = req.headers.range;

  if (range && !headers["Content-Encoding"]) {
    const match = /^bytes=(\d*)-(\d*)$/.exec(range);
    if (match) {
      const start = match[1] ? Number(match[1]) : 0;
      const end = match[2] ? Number(match[2]) : stat.size - 1;
      if (start >= stat.size || end >= stat.size || start > end) {
        res.writeHead(416, { "Content-Range": `bytes */${stat.size}` });
        res.end();
        return;
      }
      res.writeHead(206, {
        ...headers,
        "Accept-Ranges": "bytes",
        "Content-Range": `bytes ${start}-${end}/${stat.size}`,
        "Content-Length": end - start + 1,
      });
      fs.createReadStream(fullPath, { start, end }).pipe(res);
      return;
    }
  }

  res.writeHead(200, {
    ...headers,
    "Accept-Ranges": "bytes",
    "Content-Length": stat.size,
  });
  if (req.method === "HEAD") {
    res.end();
    return;
  }
  fs.createReadStream(fullPath).pipe(res);
});

server.listen(port, "127.0.0.1", () => {
  const baseUrl = `http://127.0.0.1:${port}/`;
  const reviewUrl = `${baseUrl}?review=1`;
  console.log("");
  console.log("  WaterTurn WebGL 本地预览已启动");
  console.log(`  目录：${rootDir}`);
  console.log(`  普通玩家链接：${baseUrl}`);
  console.log(`  评审直达链接：${reviewUrl}`);
  console.log("  按 Ctrl+C 停止服务");
  console.log("");

  if (!noOpen) {
    const target = openReview ? reviewUrl : baseUrl;
    const cmd = process.platform === "win32"
      ? `start "" "${target}"`
      : process.platform === "darwin"
        ? `open "${target}"`
        : `xdg-open "${target}"`;
    exec(cmd);
  }
});
