/* Read only the data the public pages request in an anonymous browser. */
const { chromium } = require("playwright-core"),
  fs = require("node:fs");
const dest = process.env.NHIPCO_STAGE || ".cache/public/";
fs.mkdirSync(dest, { recursive: true });
const pause = (ms) => new Promise((r) => setTimeout(r, ms));
// Collect only the roster, stars, items and board coordinates visible in the public quick start.
function publicBoard(row) {
  const guide = row.parentElement;
  const assetId = image => image.src.split("/").pop().split(".")[0];
  const lineup = Array.from(row.querySelectorAll(".Unit_Wrapper:has(img.Unit_img)"), unit => ({
    id: assetId(unit.querySelector("img.Unit_img")),
    stars: !!unit.querySelector(".Stars_img"),
    items: Array.from(unit.querySelectorAll(".Items_Wrapper .Item_img"), assetId),
  }));
  const positions = {};
  for (const hex of guide.querySelectorAll(".CompsBoardContainer polygon[id^='Hex_']")) {
    const pattern = hex.parentElement.querySelector("pattern");
    if (pattern?.querySelector("image")) {
      const unit = pattern.id.slice("mask-".length, -row.id.slice(4).length - 1);
      positions[unit] = Number(hex.id.slice(4));
    }
  }
  const priority = Array.from(guide.querySelectorAll(".carouselcontainer .ItemImageWrapper:has(img.Item_img)"), item => [
    assetId(item.querySelector(".Item_img")),
    Number(item.querySelector(".OccurrenceNumber")?.textContent.replace(/\D/g, "")) || 1,
  ]);
  return {
    name: row.querySelector(".Comp_Title").textContent,
    tier: row.querySelector(".CompRowTierBadge")?.textContent || "–",
    stats: row.querySelector(".Comp_Stats").innerText,
    lineup, positions, priority,
  };
}
async function collect() {
  const b = await chromium.launch({ channel: "chrome", headless: true });
  try {
    const p = await b.newPage({ locale: "en-US", viewport: { width: 1540, height: 1020 } });
    let limited = false;
    p.on("response", async (r) => {
      const url = new URL(r.url());
      if (!["data.metatft.com", "api-hc.metatft.com"].includes(url.hostname)) return;
      if (r.status() === 429) {
        limited = true;
        return;
      }
      if (!r.ok()) return;
      const name = url.pathname.split("/").pop().replace(".json", "");
      if (
        !/^(TFTSet19_latest_en_us|comps_stats|comps_data|unit_items_processed|augments_tiers|comp_details|comp_data|comps_details|comp_stats)$/.test(
          name,
        )
      ) {
        if (url.pathname.includes("comps-api")) console.log("other", name);
        return;
      }
      try {
        const obj = await r.json();
        if (name == "augments_tiers" && obj.content) delete obj.content.author;
        let file = name;
        if (["comp_details", "comp_data", "comps_details", "comp_stats"].includes(name)) {
          console.log("detail", name, url.search.slice(0, 140), Object.keys(obj));
          if (!/^\d+$/.test(String(obj.results.cluster))) return;
          file = "info" + obj.results.cluster;
          delete obj.results.proComps;
        }
        fs.writeFileSync(dest + file + ".json", JSON.stringify(obj));
      } catch {}
    });
    for (const path of ["augments", "comps"]) {
      await p.goto("https://www.metatft.com/" + path, { waitUntil: "domcontentloaded", timeout: 60000 });
      if (path == "augments") {
        await p.waitForTimeout(7500);
        if (limited) throw Error("Nguồn tạm giới hạn yêu cầu");
        continue;
      }
      await p.waitForSelector(".CompRow .Comp_Title", { timeout: 45000 });
      await pause(2000);
      const ids = () => p.locator(".CompRow[id]").evaluateAll(rows =>
        rows.map(row => row.id.slice(4)).filter(id => /^\d+$/.test(id)));
      const standard = new Set(await ids());
      const situational = p.getByRole("button", { name: "Situational", exact: true });
      if (await situational.count()) {
        await situational.evaluate(el => el.click());
        await pause(1100);
      }
      const rows = {};
      const all = await ids();
      console.log("rows", standard.size, all.length);
      for (const id of all) {
        if (limited) throw Error("Nguồn tạm giới hạn yêu cầu");
        const row = p.locator("#row_" + id);
        const title = row.locator(".Comp_Title");
        const board = p.locator("#teambuilder_" + id + " pattern image").first();
        for (let attempt = 0; attempt < 3 && !limited; attempt++) {
          await row.evaluate(el => el.scrollIntoView({ block: "center" }));
          await title.waitFor({timeout:10000});
          await pause(320);
          if (!await board.count()) await title.evaluate(el => el.click());
          if (await board.waitFor({state:"attached",timeout:6500}).then(() => true, () => false)) break;
        }
        if (limited) throw Error("Nguồn tạm giới hạn yêu cầu");
        if (!await board.count()) {
          console.warn("Missing board",id);
          continue;
        }
        await pause(200);
        rows[id] = { ...await row.evaluate(publicBoard), situational: !standard.has(id) };
        fs.writeFileSync(dest + "rows.json", JSON.stringify(rows));
        if (process.argv.includes("--probe")) break;
        await title.evaluate(el => el.click());
        await pause(1000);
      }
      if (all.some(id => !rows[id]) && !process.argv.includes("--probe")) throw Error("Incomplete public rows");
    }
  } finally {
    await b.close();
  }
}
collect().catch((e) => {
  console.error(e);
  process.exitCode = 1;
});
