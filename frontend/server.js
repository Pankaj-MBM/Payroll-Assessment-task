// Simple static file server for the /public folder (no npm packages needed).
// Run: npm start  (or: node server.js)
import http from 'node:http';
import { readFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const publicDir = path.join(path.dirname(fileURLToPath(import.meta.url)), 'public');
const port = Number(process.env.PORT) || 5500;

const contentTypes = {
  '.html': 'text/html; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.js': 'text/javascript; charset=utf-8',
  '.svg': 'image/svg+xml',
  '.ico': 'image/x-icon',
};

function send(res, status, body, type = 'text/plain; charset=utf-8') {
  res.writeHead(status, {
    'Content-Type': type,
    'Cache-Control': 'no-cache',
    'X-Content-Type-Options': 'nosniff',
  });
  res.end(body);
}

const server = http.createServer(async (req, res) => {
  if (req.method !== 'GET' && req.method !== 'HEAD') return send(res, 405, 'Method not allowed');

  let pathname;
  try {
    pathname = decodeURIComponent(new URL(req.url, 'http://localhost').pathname);
  } catch {
    return send(res, 400, 'Bad request');
  }
  if (pathname.endsWith('/')) pathname += 'index.html';

  const filePath = path.join(publicDir, pathname);
  const type = contentTypes[path.extname(filePath)];
  // only serve files inside /public
  if (!filePath.startsWith(publicDir + path.sep) || !type) return send(res, 404, 'Not found');

  try {
    send(res, 200, await readFile(filePath), type);
  } catch {
    send(res, 404, 'Not found');
  }
});

server.listen(port, () => {
  console.log(`Payroll frontend: http://localhost:${port}`);
});
