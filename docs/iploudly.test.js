// Unit tests for docs/iploudly.js. Run from the repository root: node --test docs/iploudly.test.js
"use strict";
const test = require("node:test");
const assert = require("node:assert");
const fs = require("node:fs");
const path = require("node:path");
const IPLoudly = require("./iploudly.js");

const repo = path.resolve(__dirname, "..");

test("word list is the same as python/iploudly/words.txt", () => {
  const words = fs.readFileSync(path.join(repo, "python", "iploudly", "words.txt"), "utf8")
    .split(/\r?\n/).map((w) => w.trim()).filter(Boolean);
  assert.deepStrictEqual(IPLoudly.WORDS, words);
});

test("shared vectors match testdata/vectors.csv in both directions", () => {
  const rows = fs.readFileSync(path.join(repo, "testdata", "vectors.csv"), "utf8")
    .split(/\r?\n/).slice(1).filter(Boolean);
  assert.ok(rows.length > 0);
  for (const row of rows) {
    const [ip, words] = row.split(",");
    assert.strictEqual(IPLoudly.ipToWords(ip), words, ip);
    assert.strictEqual(IPLoudly.wordsToIp(words), ip, words);
  }
});

test("decoding ignores case and accepts the usual separators", () => {
  assert.strictEqual(IPLoudly.wordsToIp("Ribbon-Panda_Actor/attic"), "192.168.1.10");
  assert.strictEqual(IPLoudly.wordsToIp("  ribbon, panda. actor  attic "), "192.168.1.10");
});

test("convert guesses the direction", () => {
  assert.deepStrictEqual(IPLoudly.convert("192.168.1.10"), { kind: "ip", output: "ribbon panda actor attic" });
  assert.deepStrictEqual(IPLoudly.convert("ribbon panda actor attic"), { kind: "words", output: "192.168.1.10" });
  assert.deepStrictEqual(IPLoudly.convert("   "), { kind: "empty", output: "" });
});

test("IPv6 text forms parse and print like Python's ipaddress", () => {
  const cases = {
    "2001:0db8:0000:0000:0000:0000:0000:0001": "2001:db8::1",
    "2001:db8:0:1:0:0:0:1": "2001:db8:0:1::1",
    "1:0:1:0:1:0:1:0": "1:0:1:0:1:0:1:0",
    "1::": "1::",
    "::ffff:c0a8:10a": "::ffff:192.168.1.10",
    "64:ff9b::192.0.2.33": "64:ff9b::c000:221",
    "1:2:3:4:5:6:7::": "1:2:3:4:5:6:7:0",
  };
  for (const [input, expected] of Object.entries(cases)) {
    assert.strictEqual(IPLoudly.wordsToIp(IPLoudly.ipToWords(input)), expected, input);
  }
});

test("random addresses round-trip", () => {
  let seed = 1234;
  const rnd = () => (seed = (seed * 1103515245 + 12345) % 2147483648) & 0xff;
  for (let n = 0; n < 2000; n++) {
    const v4 = [rnd(), rnd(), rnd(), rnd()].join(".");
    assert.strictEqual(IPLoudly.wordsToIp(IPLoudly.ipToWords(v4)), v4);
    const words = Array.from({ length: 16 }, () => IPLoudly.WORDS[rnd()]).join(" ");
    assert.strictEqual(IPLoudly.ipToWords(IPLoudly.wordsToIp(words)), words);
  }
});

test("invalid input gives helpful errors", () => {
  for (const bad of ["1.2.3", "1.2.3.256", "01.2.3.4", "1.2.3.4.5", "1:::2", "1::2::3",
    "12345::", "1:2:3:4:5:6:7:8:9", "1:2:3:4:5:6:7::8", "::1.2.3"]) {
    assert.throws(() => IPLoudly.ipToWords(bad), /not a valid IPv4 or IPv6 address/, bad);
  }
  assert.throws(() => IPLoudly.ipToWords("fe80::1%eth0"), /scope\/zone/);
  assert.throws(() => IPLoudly.wordsToIp("ribbon panda actor"), /expected 4 words .* got 3/);
  assert.throws(() => IPLoudly.wordsToIp("ribbons panda actor attic"),
    /'ribbons' is not in the word list \(did you mean 'ribbon'\?\)/);
});
