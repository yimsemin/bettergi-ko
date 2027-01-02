const assert = require("node:assert/strict");
const { readFileSync } = require("node:fs");
const { join } = require("node:path");
const { test } = require("node:test");
const { runInNewContext } = require("node:vm");

const script = join(__dirname, "../../overlay/BetterGenshinImpact/User/JsScript/SpecialtyGather");
const source = readFileSync(join(script, "main.js"), "utf8");
const materials = readFileSync(join(script, "materials.json"), "utf8");
const index = "地方特产/ko-route-list.txt";

async function gather(settings, routes, {
    party = [], completed = new Set(), records = "", cancelAt,
    timing = { elapsedMinutes: 0 }, routeMs = 0,
} = {}) {
    const ran = [];
    const messages = [];
    const token = { isCancellationRequested: false };
    let now = timing.now ?? Date.now();
    const log = (message, ...args) => {
        messages.push([message, ...args]);
        if (routeMs) now += 60000;
    };
    await runInNewContext(source, {
        settings,
        Date: { now: () => now },
        pathingScript: {
            isFile: path => path === index || routes.get(path) !== undefined,
            readTextSync: path => path === index ? [...routes.keys()].join("\n") : JSON.stringify(routes.get(path)),
            runFileFromUser: async path => {
                ran.push(path);
                now += routeMs;
                if (ran.length === cancelAt) token.isCancellationRequested = true;
                return true;
            },
        },
        file: {
            isFile: () => Boolean(records),
            readTextSync: path => path === "materials.json" ? materials : records,
            writeTextSync: (_path, text) => { records += text; return true; },
        },
        getAvatars: () => party,
        specialtyGather: {
            get elapsedMinutes() { return timing.elapsedMinutes; },
            set elapsedMinutes(value) { timing.elapsedMinutes = value; },
            requiresNewVersion: () => false,
            supports: action => action === "nahida_collect" ? party.includes("纳西妲") : party.includes("钟离"),
            hasCompleted: path => completed.has(path),
            complete: path => completed.add(path),
        },
        dispatcher: { getLinkedCancellationToken: () => token, addTimer() {} },
        RealtimeTimer: class {},
        log: { info: log, warn: log },
    });
    timing.now = now;
    return { ran, messages, records };
}

const route = (...actions) => ({
    info: {},
    positions: actions.length ? actions.map(action => ({ action })) : [{}],
});

test("나히다 없는 파티는 아마쿠모초 열매의 일반 묶음을 고른다", async () => {
    const root = "地方特产/稻妻/天云草实";
    const general = Array.from({ length: 4 }, (_, i) => `${root}/天云草实@曦/0${i + 1}-6个.json`);
    const routes = new Map([
        [`${root}/天云草实@彩虹QQ人/01-54个.json`, route("nahida_collect")],
        ...general.map(path => [path, route()]),
    ]);
    assert.deepEqual((await gather({ materials_inazuma: ["아마쿠모초 열매"] }, routes)).ran, general);
});

test("전투를 끈 콜 라피스는 대체 묶음과 돌 수 있는 지하 경로를 고른다", async () => {
    const root = "地方特产/璃月/石珀";
    const alternative = `${root}/石珀@爱凑热闹/01-10个.json`;
    const extra = `${root}/石珀地下@烤鱼/01-3个.json`;
    const routes = new Map([
        [`${root}/石珀@烤鱼/01-20个.json`, route("mining", "fight")],
        [`${root}/石珀@烤鱼/02-2个.json`, route("mining")],
        [alternative, route("mining")],
        [extra, route("mining")],
        [`${root}/石珀地下@烤鱼/02-3个.json`, route("mining", "fight")],
    ]);
    const result = await gather({ materials_liyue: ["콜 라피스"], fightRoutes: "건너뛰기" }, routes, { party: ["钟离"] });
    assert.deepEqual(result.ran, [alternative, extra]);
});

test("모래 번데기는 저성공률 묶음을 제외하고 고성공률과 지하 묶음을 돈다", async () => {
    const root = "地方特产/须弥/沙脂蛹";
    const main = `${root}/1. 高成功率路线/01-沙脂蛹-神的棋盘.json`;
    const extra = `${root}/地下线路@ddaodan/01-沙脂蛹-沙虫隧道-27个.json`;
    const low = `${root}/2. 低成功率路线（路径识别易受沙暴干扰）/02-沙脂蛹-巨人峡谷（低成功率）.json`;
    const result = await gather({ materials_sumeru: ["모래 번데기"] },
        new Map([[main, route()], [extra, route()], [low, route()]]));
    assert.deepEqual(result.ran, [main, extra]);
});

test("정지한 경로만 이어서 돈다", async () => {
    const root = "地方特产/稻妻/海灵芝";
    const first = `${root}/01-10个.json`;
    const second = `${root}/02-5个.json`;
    const third = `${root}/03-3个.json`;
    const routes = new Map([[first, route()], [second, route()], [third, route()]]);
    const completed = new Set();
    const result = await gather({ materials_inazuma: ["바다 불로초"] }, routes, { completed, cancelAt: 2 });
    assert.deepEqual(result.ran, [first, second]);
    assert.deepEqual(result.messages.find(([, path, total]) => path === 1 && total === 3),
        ["특산물 채집 경로 {Path}/{Total}", 1, 3]);
    assert.deepEqual([...completed], [first]);
    const resumed = await gather({ materials_inazuma: ["바다 불로초"], ignoreCooldown: true }, routes, { completed, records: result.records });
    assert.deepEqual(resumed.ran, [second, third]);
    const target = await gather({ materials_inazuma: ["바다 불로초"], targetCount: "10" }, routes);
    assert.deepEqual(target.ran, [first]);
});

test("파티 조건 로그는 캐릭터를 한국어 이름으로 부른다", async () => {
    const root = "地方特产/稻妻/海灵芝";
    const named = route("combat_script");
    named.positions[0].action_params = "芭芭拉 e";
    const result = await gather({ materials_inazuma: ["바다 불로초"] }, new Map([[`${root}/01-10个.json`, named]]), { party: ["钟离"] });
    assert.deepEqual(result.ran, []);
    assert.ok(result.messages.some(message => message.includes("바바라")));
});

test("재료 미선택과 경로 미설치는 작업 오류다", async () => {
    const path = "地方特产/稻妻/海灵芝/01-10个.json";
    await assert.rejects(gather({}, new Map()), /작업 설정에서 채집할 재료를 골라/);
    await assert.rejects(gather({ materials_inazuma: ["바다 불로초"] }, new Map([[path, undefined]])), /스크립트_받기\.cmd/);
});

test("특수 채집은 기본으로 돌고, 설정이나 재생성 대기로 남은 경로가 없으면 정상 종료한다", async () => {
    const path = "地方特产/璃月/石珀/01-10个.json";
    const routes = new Map([[path, route("mining")]]);
    const settings = { materials_liyue: ["콜 라피스"] };
    const party = ["钟离"];
    const first = await gather(settings, routes, { party });
    assert.deepEqual(first.ran, [path]);
    assert.deepEqual((await gather({ ...settings, abilityRoutes: "건너뛰기" }, routes, { party })).ran, []);
    assert.deepEqual((await gather(settings, routes, { party, records: first.records })).ran, []);
});

test("시간 제한은 정지와 재개를 사이에 두고 실제 경로 실행 시간만 누적한다", async () => {
    const root = "地方特产/稻妻/海灵芝";
    const paths = [1, 2, 3].map(i => `${root}/0${i}-10个.json`);
    const routes = new Map(paths.map(path => [path, route()]));
    const settings = { materials_inazuma: ["바다 불로초"], timeLimitMinutes: "1" };
    const timing = { elapsedMinutes: 0 };
    const first = await gather(settings, routes, { timing, routeMs: 20000, cancelAt: 2 });
    assert.deepEqual(first.ran, paths.slice(0, 2));
    const resumed = await gather(settings, routes, { timing, routeMs: 20000, records: first.records });
    assert.deepEqual(resumed.ran, [paths[1]]);
    assert.equal(timing.elapsedMinutes, 1);
});
