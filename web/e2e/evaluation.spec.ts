import { readFile } from "node:fs/promises";
import { expect, test } from "@playwright/test";
import { staffSession } from "./staff-fixture";

test("the live baseline benchmark reproduces the published synthetic evidence", async ({ request }) => {
  const { headers } = await staffSession(request);
  const artifact = new URL("../../evidence/demo/classifier-results.json", import.meta.url);
  const expected = JSON.parse(await readFile(artifact, "utf8"));
  for (let run = 0; run < 2; run++) {
    const report = await request.get("/api/evaluation");
    expect(report.ok()).toBe(true);
    expect(await report.json()).toEqual(expected);
  }

  const classify = async (body: string) => {
    const result = await request.post("/api/evaluation/classify", { headers, data: { body } });
    expect(result.ok()).toBe(true);
    return result.json();
  };

  expect(await classify("Call me on 2027-01-15.")).toMatchObject({
    intent: "Callback", suggestedAction: "Callback", explicitDate: "2027-01-15", requiresReview: true,
  });
  expect(await classify("Por favor, llámame.")).toMatchObject({
    intent: "Unrecognized", suggestedAction: "Escalate", explicitDate: null, requiresReview: true,
  });
  expect(await classify("Maybe call me or change my appointment.")).toMatchObject({
    intent: "Ambiguous", suggestedAction: "Escalate", requiresReview: true,
  });
});
