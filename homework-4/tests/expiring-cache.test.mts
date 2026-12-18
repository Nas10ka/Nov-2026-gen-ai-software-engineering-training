import assert from "node:assert/strict";
import { test } from "node:test";
import { ExpiringCache } from "../src/expiring-cache.ts";

function createCache<T>() {
  let now = 1_000;
  return {
    cache: new ExpiringCache<T>(() => now),
    advance(ms: number) {
      now += ms;
    },
  };
}

test("get returns undefined for a missing key", () => {
  const { cache } = createCache<string>();

  assert.equal(cache.get("missing"), undefined);
});

test("get returns a stored value before its deadline", () => {
  const { cache, advance } = createCache<string>();
  cache.set("item", "value", 100);

  advance(99);

  assert.equal(cache.get("item"), "value");
});

test("get expires a value exactly at its deadline", () => {
  const { cache, advance } = createCache<string>();
  cache.set("item", "value", 100);

  advance(100);

  assert.equal(cache.get("item"), undefined);
});

test("get expires a value after its deadline", () => {
  const { cache, advance } = createCache<string>();
  cache.set("item", "value", 100);

  advance(101);

  assert.equal(cache.get("item"), undefined);
});

test("get removes an expired entry", () => {
  const { cache, advance } = createCache<string>();
  cache.set("item", "value", 100);
  advance(100);

  cache.get("item");

  assert.equal(cache.delete("item"), false);
});

test("set replaces an existing value and resets its deadline", () => {
  const { cache, advance } = createCache<string>();
  cache.set("item", "old", 100);
  advance(50);

  cache.set("item", "new", 200);
  advance(50);

  assert.equal(cache.get("item"), "new");
  advance(150);
  assert.equal(cache.get("item"), undefined);
});

test("set can store a value again after expiration", () => {
  const { cache, advance } = createCache<string>();
  cache.set("item", "old", 100);
  advance(100);
  assert.equal(cache.get("item"), undefined);

  cache.set("item", "new", 100);

  assert.equal(cache.get("item"), "new");
});

for (const ttlMs of [0, -1, NaN, Infinity, -Infinity]) {
  test(`set rejects invalid TTL ${String(ttlMs)} without replacing a value`, () => {
    const { cache, advance } = createCache<string>();
    cache.set("item", "original", 100);

    assert.throws(() => cache.set("item", "replacement", ttlMs), RangeError);

    assert.equal(cache.get("item"), "original");
    advance(100);
    assert.equal(cache.get("item"), undefined);
  });
}

test("set accepts a positive fractional TTL", () => {
  const { cache, advance } = createCache<string>();

  cache.set("item", "value", 0.5);

  assert.equal(cache.get("item"), "value");
  advance(0.5);
  assert.equal(cache.get("item"), undefined);
});

for (const value of [0, false, "", null]) {
  test(`get preserves the stored value ${JSON.stringify(value)}`, () => {
    const { cache } = createCache<typeof value>();

    cache.set("item", value, 100);

    assert.equal(cache.get("item"), value);
  });
}

test("expiration of one key does not affect another key", () => {
  const { cache, advance } = createCache<string>();
  cache.set("short", "first", 100);
  cache.set("long", "second", 200);

  advance(100);

  assert.equal(cache.get("short"), undefined);
  assert.equal(cache.get("long"), "second");
});

test("cache instances do not share entries", () => {
  const { cache: first } = createCache<string>();
  const { cache: second } = createCache<string>();
  first.set("item", "first value", 100);

  second.set("item", "second value", 100);

  assert.equal(first.get("item"), "first value");
  assert.equal(second.get("item"), "second value");
});

test("delete removes an existing entry and returns true", () => {
  const { cache } = createCache<string>();
  cache.set("item", "value", 100);

  const removed = cache.delete("item");

  assert.equal(removed, true);
  assert.equal(cache.get("item"), undefined);
  assert.equal(cache.delete("item"), false);
});

test("delete returns false for a missing key", () => {
  const { cache } = createCache<string>();

  assert.equal(cache.delete("missing"), false);
});

test("delete returns true for an expired entry that has not been read", () => {
  const { cache, advance } = createCache<string>();
  cache.set("item", "value", 100);
  advance(100);

  assert.equal(cache.delete("item"), true);
  assert.equal(cache.get("item"), undefined);
});

test("delete leaves other keys unchanged", () => {
  const { cache } = createCache<string>();
  cache.set("first", "first value", 100);
  cache.set("second", "second value", 100);

  cache.delete("first");

  assert.equal(cache.get("second"), "second value");
});
