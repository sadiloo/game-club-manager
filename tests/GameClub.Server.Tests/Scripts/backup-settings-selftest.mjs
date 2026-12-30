import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { JSDOM } from "jsdom";

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, "../../..");
const appCode = fs.readFileSync(path.join(root, "src/GameClub.Server/wwwroot/operator/app.js"), "utf8");
const indexHtml = fs.readFileSync(path.join(root, "src/GameClub.Server/wwwroot/operator/index.html"), "utf8");
const bareHtml = indexHtml.replace(/<script[\s\S]*?<\/script>/gi, "");

function assert(cond, msg) {
  if (!cond) {
    console.error("backup-settings fail: " + msg);
    process.exit(1);
  }
}
const settle = (ms = 0) => new Promise((r) => setTimeout(r, ms));
async function until(fn, msg, ms = 4000) {
  const t0 = Date.now();
  while (Date.now() - t0 < ms) {
    if (fn()) return;
    await settle(15);
  }
  assert(false, "timeout: " + msg);
}

let savedPath = "";
const dom = new JSDOM(bareHtml, {
  url: "http://127.0.0.1/operator/",
  runScripts: "dangerously",
  pretendToBeVisual: true,
  beforeParse(window) {
    window.fetch = async (url, opts = {}) => {
      const pathOnly = String(url);
      const method = (opts.method || "GET").toUpperCase();
      if (pathOnly.includes("/api/operator/setup/status")) {
        const body = { needsSetup: false, canSetupHere: true };
        return { ok: true, status: 200, json: async () => body, text: async () => JSON.stringify(body) };
      }
      if (pathOnly.includes("/api/operator/settings/backup") && method === "GET") {
        const body = {
          secondaryBackupDir: savedPath,
          warning: savedPath ? (savedPath.startsWith("D:") ? "same_drive" : null) : "empty",
          primaryBackupDir: "D:\\Checkpoint\\backups",
        };
        return { ok: true, status: 200, json: async () => body, text: async () => JSON.stringify(body) };
      }
      if (pathOnly.includes("/api/operator/settings/backup") && method === "PUT") {
        const parsed = JSON.parse(opts.body || "{}");
        savedPath = parsed.secondaryBackupDir || "";
        const body = { secondaryBackupDir: savedPath, warning: savedPath ? null : "empty" };
        return { ok: true, status: 200, json: async () => body, text: async () => JSON.stringify(body) };
      }
      return { ok: true, status: 200, json: async () => ({}), text: async () => "{}" };
    };
  },
});
dom.window.eval(appCode);
if (typeof dom.window.setupBoot === "function") await dom.window.setupBoot();
await until(() => dom.window.document.getElementById("login") && !dom.window.document.getElementById("login").classList.contains("hidden"), "login shown");

dom.window.document.getElementById("app").classList.remove("hidden");
dom.window.document.getElementById("managerPanel").classList.remove("hidden");
dom.window.backupRefreshForRole("Manager");
await until(() => dom.window.document.getElementById("backupSecondarySection"), "backup section");
await until(() => {
  const section = dom.window.document.getElementById("backupSecondarySection");
  const body = section && section.querySelector("p.backup-muted");
  return body && body.textContent.indexOf("D:\\Checkpoint\\backups") >= 0;
}, "primary path in body");
const primaryBody = dom.window.document.getElementById("backupSecondarySection").querySelector("p.backup-muted");
assert(
  primaryBody.textContent.includes("D:\\Checkpoint\\backups") &&
    primaryBody.textContent.includes("پشتیبان روزانه ساعت ۹ صبح") &&
    primaryBody.querySelector("bdi[dir='ltr']"),
  "dynamic primary body",
);
assert(
  dom.window.document.getElementById("backupSecondarySection").querySelector("p.backup-muted").textContent.indexOf("C:\\ProgramData") < 0,
  "no hardcoded ProgramData path",
);
await until(() => {
  const warn = dom.window.document.getElementById("backupSecondaryWarn");
  return warn && warn.textContent.indexOf("بدون پوشهٔ دوم") >= 0;
}, "empty warning");

const input = dom.window.document.getElementById("backupSecondaryPath");
input.value = "C:\\OtherBackup";
input.dispatchEvent(new dom.window.Event("input"));
assert(dom.window.document.getElementById("backupSecondaryWarn").textContent !== "این پوشه روی همان دیسک پشتیبان اصلی است. اگر این دیسک خراب شود، هر دو از دست می‌روند.", "C: is not same drive as D: primary");

input.value = "D:\\OtherBackup";
input.dispatchEvent(new dom.window.Event("input"));
assert(dom.window.document.getElementById("backupSecondaryWarn").textContent === "این پوشه روی همان دیسک پشتیبان اصلی است. اگر این دیسک خراب شود، هر دو از دست می‌روند.", "same drive warning");

input.value = "D:\\CheckpointBackup";
dom.window.document.getElementById("backupSaveBtn").click();
await until(() => savedPath === "D:\\CheckpointBackup", "saved path");
dom.window.backupRefreshForRole("Manager");
await until(() => dom.window.document.getElementById("backupSecondaryPath").value === "D:\\CheckpointBackup", "reload keeps path");

const warn = dom.window.document.getElementById("backupSecondaryWarn");
assert(warn.classList.contains("alert") || warn.classList.contains("cp-warning"), "warning box");
await until(() => !dom.window.document.getElementById("backupCheckBtn").disabled, "check enabled");
input.value = "";
input.dispatchEvent(new dom.window.Event("input"));
dom.window.document.getElementById("backupCheckBtn").click();
await until(() => dom.window.document.getElementById("backupSecondaryWarn").textContent.indexOf("بدون پوشهٔ دوم") >= 0, "empty check warning");
assert(dom.window.document.getElementById("backupSaveResult").textContent !== "این مسیر روی سرور پیدا شد و قابل نوشتن است.", "empty check is not success");
assert(dom.window.document.getElementById("backupSecondaryWarn").textContent.indexOf("بدون پوشهٔ دوم") >= 0, "empty check warning");

input.value = "D:\\CheckpointBackup";
input.dispatchEvent(new dom.window.Event("input"));
assert(dom.window.document.getElementById("backupSaveResult").textContent === "", "edit clears result");

dom.window.backupRefreshForRole("Operator");
assert(!dom.window.document.getElementById("backupSecondarySection"), "operator hides backup");

console.log("backup-settings-selftest: ok");
