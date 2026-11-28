// 文件名: serve.js
// 作 者: AI自动生成
// 创建时间: 2026-11-28
// 功能描述: 官网本地预览服务器。以 Node 内置模块提供静态文件服务，
//           便于在浏览器中检查宣发站点效果（无需任何第三方依赖）
// 作用域: 模块内部专用（website 目录）
// 依赖关系: Node.js 内置 http / fs / path

const http = require("http");
const fs = require("fs");
const path = require("path");

const root = __dirname;
const port = Number(process.argv[2]) || 4321;

const types = {
  ".html": "text/html; charset=utf-8",
  ".css": "text/css; charset=utf-8",
  ".js": "application/javascript; charset=utf-8",
  ".png": "image/png",
  ".jpg": "image/jpeg",
  ".svg": "image/svg+xml",
  ".ico": "image/x-icon",
};

http
  .createServer((request, response) => {
    const urlPath = decodeURIComponent(request.url.split("?")[0]);
    const relative = urlPath === "/" ? "index.html" : urlPath.replace(/^\/+/, "");
    const target = path.join(root, relative);

    // 防止路径穿越到 website 目录之外
    if (!target.startsWith(root)) {
      response.writeHead(403).end("forbidden");
      return;
    }

    fs.readFile(target, (error, data) => {
      if (error) {
        response.writeHead(404, { "Content-Type": "text/plain; charset=utf-8" }).end("404");
        return;
      }
      response.writeHead(200, {
        "Content-Type": types[path.extname(target).toLowerCase()] || "application/octet-stream",
        "Cache-Control": "no-cache",
      });
      response.end(data);
    });
  })
  .listen(port, () => {
    console.log(`RapidOCR 官网预览：http://localhost:${port}`);
  });
