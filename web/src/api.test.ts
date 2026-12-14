import { describe, expect, it } from "vitest";
import { isoLocal, label, localInstant, searchPath } from "./api";

// Keep the DST cases deterministic regardless of the host machine timezone.
const nodeProcess = (globalThis as typeof globalThis & { process?: { env: Record<string, string | undefined> } }).process;
if (nodeProcess) nodeProcess.env.TZ = "America/New_York";

describe("staff interface helpers", () => {
  it("preserves false values in API query parameters", () => {
    expect(searchPath("/api/tasks", { open: false, page: 2, q: "", filter: undefined })).toBe("/api/tasks?open=false&page=2");
  });

  it("formats workflow states and accepted channel labels", () => {
    expect(label("ReadyForContact")).toBe("Ready For Contact");
    expect(label("Sms")).toBe("SMS");
  });

  it("formats a machine-local form value without adding a timezone offset", () => {
    expect(isoLocal(new Date(2026, 11, 10, 9, 30).getTime())).toBe("2026-12-10T09:30");
  });

  it("rejects a local time in a daylight-saving gap", () => {
    expect(() => localInstant("2026-03-08T02:30", "")).toThrow(/daylight-saving gap/);
  });

  it("requires an occurrence when a local time repeats", () => {
    expect(() => localInstant("2026-11-01T01:30", "")).toThrow(/local time repeats/);
  });

  it("selects the earlier or later occurrence of a repeated local time", () => {
    expect(localInstant("2026-11-01T01:30", "earlier")).toBe("2026-11-01T05:30:00.000Z");
    expect(localInstant("2026-11-01T01:30", "later")).toBe("2026-11-01T06:30:00.000Z");
  });
});
