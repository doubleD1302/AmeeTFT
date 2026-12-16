import { activeTraits, tierOrder } from "./core.js";
import { compCore } from "./comps.js";

// Derived recommendations stay separate from the source links, tiers and training data.
const cache = new WeakMap();
const bands = new Set([
  "KDA",
  "OceanSong",
  "Pentakill",
  "TrueDamage",
  "DemonVision",
  "Jazz",
  "Illbeats",
  "GlitterBomb",
  "Heartsteel",
  "Heavenscale",
  "IonicSpark",
  "Virtuosos",
  "Renegade",
]);
const traitCode = (id) => id.slice(3).replace(/19$/, "");
const count = (list, fn) => list.filter(fn).length;

function profile(db, c) {
  const { carry, damage } = compCore(db, c);
  const cells = c.ids.map((u) => ({ u, items: c.gear[u] || [], stars: c.stars.includes(u) ? 3 : 2 }));
  const units = c.ids.map((id) => db.units[id]);
  const traits = activeTraits(db, cells).filter((t) => t.on && !t.id.includes("Unique"));
  const gear = cells.flatMap((s) => s.items);
  const parts = gear.flatMap((i) => db.items[i]?.recipe ?? []);
  const ranged = db.units[damage].rng > 2;
  const front = count(units, (u) => u.rng <= 2);
  const tanks = count(units, (u) => u.role.includes("Tank"));
  const fighters = count(units, (u) => /Fighter|Assassin/.test(u.role));
  const role = db.units[damage].role;
  const high = count(units, (u) => u.cost >= 4);
  const fast = c.style.startsWith("Fast");
  const roll = c.style.startsWith("lvl");
  const copies = (cost) => count(units, (u) => u.cost === cost);
  const starCost = (cost) => c.stars.some((i) => db.units[i]?.cost === cost);
  return {
    c,
    carry,
    units,
    traits,
    gear,
    parts,
    front,
    tanks,
    fighters,
    role,
    ranged,
    high,
    fast,
    roll,
    copies,
    starCost,
    named: db.units[carry],
    equipped: cells.filter((s) => s.items.length).length,
  };
}

function fit(db, p, id, aug, trait, gifts) {
  const { c, units, traits, front, tanks, fighters, role, ranged, high, fast, roll, copies, starCost, named } = p;
  const key = id.slice(3);
  const direct = c.links[id];
  if (c.hero === id) return [10, "Lõi tướng của bài"];
  if (c.hero || key.endsWith("_HeroAugment")) return;
  if (c.situational && !(trait && /Crown|Circlet/.test(key) && c.n.startsWith(db.traits[trait].n + " "))) return;
  if (key === "19_HundredPercentChanceOfSlay")
    return c.ids.includes("DA_Kaisa19") && c.ids.includes("DA_Evelynn19") ? [10, "Có cả Kai’Sa và Evelynn"] : null;
  if (trait) {
    const n = count(units, (u) => u.traits.includes(trait));
    const label = db.traits[trait].n;
    if (key.endsWith("_SmallSquad")) return n > 0 && n < 3 ? [6 + n, n + " tướng " + label] : null;
    if (!n || (!direct && !traits.some((t) => t.id === trait) && !/Circlet|Crown|ManagementTrack/.test(key)))
      return;
    return [Math.min(10, 3 + n + (c.n.startsWith(label + " ") ? 2 : 0)), n + " tướng " + label];
  }
  if (direct && !direct.startsWith("Giáo án")) return [6, direct];
  const gift = gifts.find((i) => p.gear.includes(i));
  if (gift) return [8, "Dùng " + db.items[gift].n];
  if (direct)
    return [
      5,
      roll
        ? "Tìm bản sao ở cấp " + c.style.slice(-1)
        : fast
          ? "Ưu tiên lên cấp " + c.style.slice(-1)
          : "Trang bị linh hoạt",
    ];
  const test = (re) => re.test(key);
  if (test(/^19_RareCollection/)) {
    const n = count(units, (u) => u.unlock);
    return n >= 2 ? [Math.min(9, 3 + n), n + " tướng cần mở khóa"] : null;
  }
  if (test(/^19_AimHigh/)) {
    const n = count(units, (u) => u.unlock && u.cost === 5);
    return n >= 2 ? [8, "Có nhiều tướng 5 vàng cần mở khóa"] : null;
  }
  if (test(/BattleOfTheBands/)) {
    const n = count(traits, (t) => bands.has(traitCode(t.id)));
    return n >= 2 ? [4 + n, n + " ban nhạc kích hoạt"] : null;
  }
  if (test(/KnowYourEnemy/))
    return traits.length >= 5 ? [Math.min(7, traits.length), "Nhiều tộc hệ để trùng với đối thủ"] : null;
  if (test(/NoScoutNoPivot|EarlyLearnings/)) return roll && named.cost <= 3 ? [6, "Giữ chủ lực từ sớm"] : null;
  if (test(/HealingOrbs|CelestialBlessing/)) return fighters >= 2 ? [5, "Hồi phục cho tuyến cận chiến"] : null;
  if (test(/Verticality|ReunionShow/)) {
    const best = traits.find((t) => db.traits[t.id].count !== "stars" && t.n >= 4);
    return best ? [Math.min(9, best.n + 1), best.n + " " + db.traits[best.id].n] : null;
  }
  if (test(/BronzeForLife/)) {
    const n = count(traits, (t) => db.traits[t.id].steps.length > 1 && db.traits[t.id].steps[0] === t.milestone);
    return n >= 3 ? [Math.min(9, n + 2), n + " tộc hệ ở mốc đầu"] : null;
  }
  if (
    test(
      /TraitTree|BranchingOut|SpreadingRoots|TraitLadder|Flexible|TacticiansKitchen|UrfsGrabBag|WeStickTogether|^URF$/,
    )
  )
    return traits.length >= 4 ? [Math.min(7, traits.length), "Nhiều hướng ghép ấn"] : null;
  if (test(/BacklineBlueprint/))
    return named.cost === 3 && !named.role.includes("Tank") ? [7, "Chủ lực 3 vàng"] : null;
  if (test(/FrontlineFoundation/))
    return units.some((u) => u.cost === 1 && u.role.includes("Tank")) ? [roll ? 6 : 4, "Đỡ đòn 1 vàng"] : null;
  if (test(/ForgeAFriend|BuildABud|StarOfTheShow|MissedConnections|^WorththeWait$/))
    return copies(1) && (key !== "StarOfTheShow" || units.some((u) => u.cost === 1 && !u.role.includes("Tank")))
      ? [starCost(1) ? 8 : 3, starCost(1) ? "Tìm tướng 1 vàng 3 sao" : "Dùng tướng 1 vàng"]
      : null;
  if (test(/WorththeWaitII|ChampDelivery|KickStart/))
    return copies(2) ? [starCost(2) ? 8 : 3, "Có tướng 2 vàng"] : null;
  if (test(/FOURcing|GoodFOURtune/)) return copies(4) ? [named.cost === 4 ? 8 : 4, "Dùng tướng 4 vàng"] : null;
  if (test(/GildedSteel|DuoQueue|OneTwoFive/)) return copies(5) ? [4 + copies(5), "Có tướng 5 vàng"] : null;
  if (test(/DuplicatorDeal/)) return !c.stars.length && high >= 3 ? [6, "Nâng tướng đắt tiền lên 2 sao"] : null;
  if (
    test(
      /MaxBuild|HardBargain|ClearMind|ClutteredMind|LateGameSpecialist|BirthdayReunion|UpwardMobility|CursedCrown|GoingLong|SoloLeveling|TimeSkip|CaretakersFavor|BodyguardTraining|LateGameScaling|CaretakersAlly|GildedSteel|Recombobulator|Dummify|GoldenEgg|FutureFocused/,
    ) ||
    (aug.tags.includes("econ") && / XP|kinh nghiệm/i.test(aug.desc))
  )
    return fast ? [c.style === "Fast 9" ? 6 : 5, "Lên cấp " + c.style.at(-1) + " để tìm chủ lực"] : null;
  if (
    test(
      /Cloning|DoubleTrouble|HeroicGrabBag|WeightTheWorth|OneTwosThree|ShoppingSpree|TeamBuilding|ChampionAirdrop/,
    ) ||
    (aug.tags.includes("econ") && /lượt đổi/i.test(aug.desc))
  )
    return roll && c.stars.length
      ? [Math.min(7, 4 + c.stars.length), "Tìm tướng 3 sao ở cấp " + c.style.at(-1)]
      : null;

  if (test(/GlassCannon|ItsMeBaby|TheTower|ArmorStand|ZZRot|Omelas/))
    return ranged ? [6, "Chủ lực hàng sau"] : null;
  if (test(/FighterFlight|SubmitToThePit|FindYourCenter/))
    return fighters >= 2 ? [Math.min(8, 3 + fighters), "Nhiều đấu sĩ hoặc sát thủ"] : null;
  if (test(/TwinGuardians/)) return tanks >= 2 ? [front === 2 ? 8 : 4, "Xếp đúng 2 tướng ở hàng đầu"] : null;
  if (test(/CarveAPath|FocusedFire|DeadlierBlades/))
    return role.startsWith("Attack") ? [6, "Chủ lực vật lý"] : null;
  if (test(/DeadlierCaps|ChaliceOfPower/)) return role.startsWith("Magic") ? [6, "Chủ lực phép"] : null;
  if (test(/CryMeARiver|WovenMagic|CyberneticUplink|FlowingTears|SeraphimsStaff/))
    return /Caster/.test(role) ? [6, "Chủ lực dùng kỹ năng"] : null;
  if (test(/ThatsThatEspresso|ClockworkAccelerator|ZekesHerald|ChallengersGrace/))
    return /Marksman|Fighter/.test(role) ? [6, "Ưu tiên tốc độ đánh"] : null;
  if (
    test(
      /Electrocharge|PlotArmor|ExtraBuckles|BaronsLair|TheDrop|Ascension|GiantAndMighty|ArcaneViktory|Corrosion|GroupHug|SoulAwakening|RanduinsOmen|HeartOfSteel|ForgedInStrength|SpiritOfRedemption|SoloPlate|PromisedProtection/,
    )
  )
    return tanks >= 2 && front >= 3
      ? [Math.min(7, 2 + tanks + Math.floor(front / 2)), "Tuyến trước giữ giao tranh lâu"]
      : null;
  if (test(/MakeshiftArmor|GoodForSomething/))
    return units.length - p.equipped >= 4 ? [5, "Nhiều tướng không cần cầm đồ"] : null;
  if (test(/JeweledLotus/))
    return !p.gear.some((i) => i === "DA_InfinityEdge" || i === "DA_JeweledGauntlet")
      ? [6, "Tiết kiệm trang bị chí mạng kỹ năng"]
      : null;
  if (test(/DangerousDuet/)) return units.length % 2 === 0 ? [5, "Có thể xếp tướng theo cặp"] : null;
  if (aug.tags.includes("items")) {
    const components = p.parts.filter((i) => aug.desc.includes(db.items[i]?.n));
    if (components.length) return [Math.min(7, 3 + components.length), "Cần " + db.items[components[0]].n];
    if (p.equipped >= 3) return [Math.min(5, p.equipped), "Có nhiều tướng dùng trang bị"];
    return;
  }
  if (aug.tags.includes("econ"))
    return fast && high >= 3
      ? [Math.min(5, high), "Cần vàng để lên cấp và mua tướng"]
      : roll && c.stars.length >= 2
        ? [3, "Cần vàng để tìm nhiều tướng 3 sao"]
        : null;
  if (aug.tags.includes("combat")) return [2, "Tăng sức mạnh toàn đội"];
  return [1, "Lõi đa dụng · chọn theo khung bài"];
}

export function augmentFits(db) {
  if (cache.has(db)) return cache.get(db);
  const profiles = db.comps.map((c) => profile(db, c));
  const traits = Object.keys(db.traits).filter((id) => !id.includes("Unique"));
  const items = Object.keys(db.items).filter((i) => db.items[i].recipe?.length === 2);
  const byComp = Object.fromEntries(db.comps.map((c) => [c.id, {}]));
  const byAug = {};
  for (const [id, aug] of Object.entries(db.augs)) {
    const key = id
      .slice(3)
      .replace(/^Augment19_|^19_/, "")
      .replace(/^Classical19/, "Virtuosos19")
      .toLowerCase();
    const trait = traits.find((t) => {
      const code = traitCode(t).toLowerCase();
      return (
        key.startsWith(code + "19_") ||
        key.startsWith(code + "_") ||
        (["crown", "circlet", "prismatictour", "prismatictourplus"].includes(key.slice(code.length)) &&
          key.startsWith(code))
      );
    });
    const gifts = items.filter((i) => aug.desc.toLowerCase().includes(db.items[i].n.toLowerCase()));
    const matches = [];
    for (const p of profiles) {
      const result = fit(db, p, id, aug, trait, gifts);
      if (!result) continue;
      const [score, reason] = result;
      matches.push({ c: p.c, carry: p.carry, score, reason });
      byComp[p.c.id][id] = score;
    }
    byAug[id] = matches.sort(
      (a, b) => b.score - a.score || tierOrder(a.c.tier) - tierOrder(b.c.tier) || b.c.count - a.c.count,
    );
  }
  const result = { byComp, byAug };
  cache.set(db, result);
  return result;
}
