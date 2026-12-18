import fs from "node:fs";
import path from "node:path";
import vm from "node:vm";
import { fileURLToPath } from "node:url";

const here = path.dirname(fileURLToPath(import.meta.url));
const cpPath = path.resolve(here, "../../../src/GameClub.Server/wwwroot/operator/cp-layer.js");
const code = fs.readFileSync(cpPath, "utf8");
const ctx = {
  console,
  atob: (s) => Buffer.from(s, "base64").toString("binary"),
  Buffer,
  module: { exports: {} },
  exports: {},
};
vm.createContext(ctx);
vm.runInContext(code, ctx);
const {
  cpParseMoney,
  cpParseInt,
  cpJalaliIsLeapYear,
  cpJalaliDaysInMonth,
  cpJalaliIsValidDate,
} = ctx.module.exports;

function assert(cond, msg) {
  if (!cond) {
    console.error("s51-04-helpers fail: " + msg);
    process.exit(1);
  }
}

function expectMoney(raw, expect) {
  const r = cpParseMoney(raw, expect.positive ? { positive: true } : undefined);
  if (expect.ok) {
    assert(r.ok === true && r.value === expect.value, `money ok ${JSON.stringify(raw)} got ${JSON.stringify(r)}`);
  } else {
    assert(r.ok === false && r.reason === expect.reason && r.value == null, `money reject ${JSON.stringify(raw)} got ${JSON.stringify(r)}`);
  }
}

// M-MONEY-GROUPING
expectMoney("۱۲٬۵۰۰", { ok: true, value: 12500 });
expectMoney("1,250,000", { ok: true, value: 1250000 });
expectMoney("۱۲٬۵۰", { ok: false, reason: "format" });
expectMoney("٬۵۰۰", { ok: false, reason: "format" });
expectMoney("۱۲۵۰۰٬", { ok: false, reason: "format" });
expectMoney("۱۲٬٬۵۰۰", { ok: false, reason: "format" });

// M-MONEY-DIGITS
expectMoney("١٢٣", { ok: true, value: 123 });
expectMoney("1۲3", { ok: true, value: 123 });
expectMoney("۱۲ ۵۰۰", { ok: false, reason: "format" });
expectMoney("12.5", { ok: false, reason: "format" });
expectMoney("-5", { ok: false, reason: "format" });
expectMoney("۵تومان", { ok: false, reason: "format" });

// M-MONEY-LEADING-ZERO / zero
expectMoney("۰۵۰۰", { ok: false, reason: "leadingZero" });
expectMoney("0,500", { ok: false, reason: "leadingZero" });
expectMoney("0", { ok: true, value: 0 });
expectMoney("0", { ok: false, reason: "zero", positive: true });

// M-MONEY-15
expectMoney("999999999999999", { ok: true, value: 999999999999999 });
expectMoney("9999999999999999", { ok: false, reason: "tooLong" });
expectMoney("999,999,999,999,999", { ok: true, value: 999999999999999 });

// M-MONEY-REASON
expectMoney("", { ok: false, reason: "empty" });
expectMoney("   ", { ok: false, reason: "empty" });

// M-INT-*
assert(cpParseInt("۰۵").ok && cpParseInt("۰۵").value === 5, "int leading zero");
assert(!cpParseInt("1,2").ok, "int sep");
assert(!cpParseInt("1٬2").ok, "int sep2");
assert(!cpParseInt("1234567890123456").ok && cpParseInt("1234567890123456").reason === "tooLong", "int 16");

// M-JALALI-LEAP / ESFAND / N1
for (const y of [1375, 1399, 1403, 1408, 1511]) {
  assert(cpJalaliIsLeapYear(y) === true, "leap " + y);
}
for (const y of [1404, 1407, 1510, 1497]) {
  assert(cpJalaliIsLeapYear(y) === false, "nonleap " + y);
}
assert(cpJalaliDaysInMonth(1403, 12) === 30 && cpJalaliIsValidDate(1403, 12, 30), "esfand leap");
assert(cpJalaliDaysInMonth(1404, 12) === 29 && !cpJalaliIsValidDate(1404, 12, 30), "esfand nonleap");
assert(cpJalaliIsValidDate(1403, 7, 30) && !cpJalaliIsValidDate(1403, 7, 31), "month7");
assert(!cpJalaliIsValidDate(1403, 13, 1), "month13");

console.log("s51-04-helpers-selftest: ok");
