/*
 * IP Loudly in the browser: the default (unseeded) mapping between IP addresses
 * and plain-English words, matching python/iploudly/core.py and csharp/IPLoudly/IpWords.cs.
 *
 * The word list below is a copy of python/iploudly/words.txt (word n = byte value n).
 * docs/iploudly.test.js checks that the copy stays identical to words.txt.
 */
(function (root) {
  "use strict";

  var WORDS = [
    "acorn", "actor", "alarm", "album", "anchor", "angel", "apple", "apron",
    "arrow", "atlas", "attic", "award", "bacon", "badge", "bamboo", "banana",
    "barrel", "basket", "beaver", "beetle", "bench", "bicycle", "bird", "bison",
    "blanket", "boat", "bottle", "bridge", "brush", "bubble", "bucket", "butter",
    "cabin", "cactus", "camel", "candle", "carrot", "castle", "chair", "cherry",
    "chicken", "circus", "cloud", "coconut", "coffee", "comet", "cookie", "copper",
    "cotton", "cowboy", "crayon", "cricket", "crown", "cupcake", "daisy", "dancer",
    "dentist", "diamond", "dinner", "doctor", "dolphin", "donkey", "dragon", "drum",
    "duck", "eagle", "earth", "echo", "elbow", "elephant", "engine", "eraser",
    "evening", "falcon", "farmer", "feather", "fence", "finger", "fish", "flag",
    "forest", "fossil", "fox", "frog", "fruit", "funnel", "garden", "giant",
    "ginger", "giraffe", "glass", "glove", "goat", "gold", "grape", "guitar",
    "hammer", "harp", "helmet", "hero", "hill", "hippo", "hockey", "honey",
    "hotel", "house", "hunter", "icicle", "igloo", "insect", "iron", "island",
    "ivory", "jacket", "jelly", "jewel", "jigsaw", "juice", "jungle", "kangaroo",
    "kayak", "kettle", "king", "kitten", "kiwi", "koala", "ladder", "lake",
    "lamp", "lantern", "lemon", "library", "lion", "lizard", "lobster", "lunch",
    "magnet", "mango", "maple", "marble", "meadow", "melon", "mirror", "mitten",
    "monkey", "moon", "mountain", "muffin", "museum", "napkin", "needle", "nest",
    "nickel", "noodle", "nugget", "nurse", "ocean", "office", "olive", "onion",
    "orange", "orbit", "otter", "oven", "owl", "oyster", "paddle", "palace",
    "panda", "paper", "parrot", "peach", "pencil", "pepper", "piano", "picnic",
    "pillow", "pirate", "pizza", "planet", "pocket", "potato", "pumpkin", "puppy",
    "puzzle", "queen", "quilt", "rabbit", "radio", "rainbow", "raven", "rhino",
    "ribbon", "river", "robot", "rocket", "ruler", "saddle", "salad", "sandal",
    "scarf", "school", "shark", "shell", "ship", "silver", "singer", "skate",
    "snake", "soap", "soldier", "spider", "spoon", "squirrel", "star", "sugar",
    "summer", "swan", "sweater", "table", "teapot", "tent", "ticket", "tiger",
    "toast", "tomato", "tooth", "tower", "tractor", "tree", "trumpet", "tulip",
    "tunnel", "turtle", "umbrella", "uncle", "unicorn", "valley", "vase", "velvet",
    "village", "violin", "volcano", "wagon", "walnut", "water", "winter", "wizard",
    "wolf", "worm", "wrist", "yarn", "yellow", "yogurt", "zebra", "zipper",
  ];

  var INDEX = {};
  var BY_PREFIX = {};
  WORDS.forEach(function (w, i) {
    INDEX[w] = i;
    BY_PREFIX[w.slice(0, 3)] = w;
  });

  // Same separators as the Python/C# decoders: whitespace, hyphens, commas, dots, underscores, slashes.
  var SEPARATORS = /[\s\-,._/]+/;

  function invalid(text) {
    return new Error("'" + text + "' is not a valid IPv4 or IPv6 address");
  }

  // Strict dotted-quad: 4 decimal parts 0-255, no leading zeros (like Python's ipaddress).
  function parseIPv4(text) {
    var parts = text.split(".");
    if (parts.length !== 4) return null;
    var bytes = [];
    for (var i = 0; i < 4; i++) {
      var p = parts[i];
      if (!/^\d{1,3}$/.test(p) || (p.length > 1 && p[0] === "0")) return null;
      var n = parseInt(p, 10);
      if (n > 255) return null;
      bytes.push(n);
    }
    return bytes;
  }

  function parseGroups(text) {
    if (text === "") return [];
    var groups = text.split(":");
    var out = [];
    for (var i = 0; i < groups.length; i++) {
      if (!/^[0-9a-fA-F]{1,4}$/.test(groups[i])) return null;
      out.push(parseInt(groups[i], 16));
    }
    return out;
  }

  // IPv6 with optional "::" and optional trailing dotted IPv4 (e.g. ::ffff:192.168.1.10).
  function parseIPv6(text) {
    if (text.indexOf("%") !== -1) {
      throw new Error("IPv6 scope/zone IDs (the '%...' suffix) cannot be encoded");
    }
    var tail = [];
    var lastColon = text.lastIndexOf(":");
    if (lastColon === -1) return null;
    var last = text.slice(lastColon + 1);
    if (last.indexOf(".") !== -1) {
      var v4 = parseIPv4(last);
      if (!v4) return null;
      tail = [(v4[0] << 8) | v4[1], (v4[2] << 8) | v4[3]];
      text = text.slice(0, lastColon + 1) + "0"; // placeholder group, replaced below
    }
    var groups;
    var halves = text.split("::");
    if (halves.length > 2) return null;
    if (halves.length === 2) {
      var head = parseGroups(halves[0]);
      var rest = parseGroups(halves[1]);
      if (!head || !rest) return null;
      if (tail.length) rest.pop();
      var missing = 8 - tail.length - head.length - rest.length;
      if (missing < 1) return null;
      groups = head.concat(new Array(missing).fill(0), rest, tail);
    } else {
      groups = parseGroups(text);
      if (!groups) return null;
      if (tail.length) groups.pop();
      groups = groups.concat(tail);
      if (groups.length !== 8) return null;
    }
    var bytes = [];
    groups.forEach(function (g) {
      bytes.push(g >> 8, g & 0xff);
    });
    return bytes;
  }

  function parseIp(ip) {
    var text = String(ip).trim();
    var bytes = text.indexOf(":") !== -1 ? parseIPv6(text) : parseIPv4(text);
    if (!bytes) throw invalid(ip);
    return bytes;
  }

  // RFC 5952 text form, the same as Python's str(ipaddress.IPv6Address).
  function formatIPv6(bytes) {
    var groups = [];
    for (var i = 0; i < 16; i += 2) groups.push((bytes[i] << 8) | bytes[i + 1]);
    // IPv4-mapped addresses (::ffff:a.b.c.d) are shown with a dotted tail.
    var mapped = groups.slice(0, 5).every(function (g) { return g === 0; }) && groups[5] === 0xffff;
    if (mapped) return "::ffff:" + bytes.slice(12).join(".");
    // Longest run (length >= 2) of zero groups; the first one wins a tie.
    var bestStart = -1, bestLen = 0;
    for (var s = 0; s < 8; ) {
      if (groups[s] !== 0) { s++; continue; }
      var e = s;
      while (e < 8 && groups[e] === 0) e++;
      if (e - s > bestLen && e - s >= 2) { bestStart = s; bestLen = e - s; }
      s = e;
    }
    var hex = groups.map(function (g) { return g.toString(16); });
    if (bestStart === -1) return hex.join(":");
    return hex.slice(0, bestStart).join(":") + "::" + hex.slice(bestStart + bestLen).join(":");
  }

  /** IP address text -> array of words (4 for IPv4, 16 for IPv6). */
  function ipToWordList(ip) {
    return parseIp(ip).map(function (b) { return WORDS[b]; });
  }

  /** IP address text -> words joined by `separator` (default a single space). */
  function ipToWords(ip, separator) {
    return ipToWordList(ip).join(separator === undefined ? " " : separator);
  }

  /** Words (any case, any supported separator) -> IP address text. */
  function wordsToIp(words) {
    var tokens = String(words).trim().toLowerCase().split(SEPARATORS).filter(Boolean);
    if (tokens.length !== 4 && tokens.length !== 16) {
      throw new Error("expected 4 words (IPv4) or 16 words (IPv6), got " + tokens.length);
    }
    var bytes = tokens.map(function (t) {
      if (!Object.prototype.hasOwnProperty.call(INDEX, t)) {
        var hint = BY_PREFIX[t.slice(0, 3)];
        throw new Error("'" + t + "' is not in the word list" + (hint ? " (did you mean '" + hint + "'?)" : ""));
      }
      return INDEX[t];
    });
    return bytes.length === 4 ? bytes.join(".") : formatIPv6(bytes);
  }

  /** Guess the direction: anything with a digit or colon is an IP, otherwise words. */
  function convert(text) {
    var t = String(text).trim();
    if (t === "") return { kind: "empty", output: "" };
    if (/[0-9:]/.test(t)) return { kind: "ip", output: ipToWords(t) };
    return { kind: "words", output: wordsToIp(t) };
  }

  var api = {
    WORDS: WORDS,
    ipToWordList: ipToWordList,
    ipToWords: ipToWords,
    wordsToIp: wordsToIp,
    convert: convert
  };

  if (typeof module === "object" && module.exports) module.exports = api;
  else root.IPLoudly = api;
})(this);
