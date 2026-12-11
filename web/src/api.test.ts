import { describe, expect, it } from "vitest";
import { isoLocal, label, searchPath } from "./api";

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
});
