(async () => {
    const indexPath = "地方特产/ko-route-list.txt";
    const recordPath = "cooldown.log";
    const cooldown = 48 * 60 * 60 * 1000;
    const regions = ["mondstadt", "liyue", "inazuma", "sumeru", "fontaine", "natlan", "nodkrai", "snezhnaya"];
    const token = dispatcher.getLinkedCancellationToken();

    const abilities = {
        nahida_collect: "나히다",
        linnea_mining: "린네아",
        mining: "광석을 깰 수 있는 캐릭터",
        hydro_collect: "물 원소 채집 캐릭터",
        electro_collect: "번개 원소 채집 캐릭터",
        anemo_collect: "바람 원소 채집 캐릭터",
        pyro_collect: "불 원소 채집 캐릭터"
    };
    // 한국어판: 경로의 간이 전략이 이름으로 부르는 캐릭터. 없는 이름은 "지정 캐릭터"로 알린다.
    const avatarNames = {
        "芭芭拉": "바바라", "丽莎": "리사", "瓦雷莎": "바레사", "八重神子": "야에 미코", "白术": "백출",
        "芙宁娜": "푸리나", "迪希雅": "데히야", "纳西妲": "나히다", "玛薇卡": "마비카",
        "爱可菲": "에스코피에", "伊涅芙": "이네파"
    };
    const normalize = path => path.replace(/\\/g, "/");
    const filename = path => path.slice(path.lastIndexOf("/") + 1);
    const estimate = path => Number(filename(path).match(/(\d+)个/)?.[1] || 0);

    function limit(key, label) {
        const text = String(settings[key] ?? "").trim();
        if (text === "") return 0;
        const value = Number(text);
        if (!/^\d+$/.test(text) || !Number.isSafeInteger(value)) {
            throw new Error(label + "에 0 이상의 정수를 넣어 주세요.");
        }
        return value;
    }

    function getSelection(materials) {
        const names = new Set(regions.flatMap(region => Array.from(settings["materials_" + region] || [])));
        return materials.filter(material => names.has(material.name));
    }

    function listLocal(folder) {
        if (token.isCancellationRequested || !pathingScript.isFolder(folder)) return [];
        const paths = Array.from(pathingScript.readPathSync(folder), normalize);
        return paths.flatMap(path => pathingScript.isFolder(path) ? listLocal(path) : [path]);
    }

    function chooseRoutes(material, candidates) {
        const bundles = new Map();
        for (const route of candidates) {
            const path = route.path;
            const relative = path.slice(material.path.length + 1);
            const slash = relative.indexOf("/");
            const bundle = slash < 0 ? "" : relative.slice(0, slash);
            if (!bundles.has(bundle)) bundles.set(bundle, []);
            bundles.get(bundle).push(route);
        }

        const extras = material.extraBundles || [];
        const main = [...bundles.keys()].filter(name => !extras.includes(name)).sort().sort((left, right) => {
            const priority = name => name === "" || name.startsWith("1. 高成功率") ? 0 : /^(有草神|草神收集)/.test(name) ? 2 : 1;
            return priority(left) - priority(right)
                || bundles.get(right).reduce((sum, route) => sum + route.count, 0) - bundles.get(left).reduce((sum, route) => sum + route.count, 0)
                || bundles.get(right).length - bundles.get(left).length;
        })[0];
        return [main, ...extras].flatMap(bundle => bundles.get(bundle) || []);
    }

    function readCooldown() {
        const records = new Map();
        if (!file.isFile(recordPath)) return records;
        const text = file.readTextSync(recordPath);
        let damaged = !text;
        for (const line of text.split(/\r?\n/).filter(line => line.trim())) {
            try {
                const record = JSON.parse(line);
                if (typeof record.path !== "string" || !Number.isSafeInteger(record.at) || record.at <= 0 || record.at > Date.now()) {
                    throw new Error();
                }
                if (Date.now() - record.at < cooldown) records.set(record.path, record.at);
            } catch {
                damaged = true;
            }
        }
        if (damaged) log.warn("읽을 수 없는 채집 기록을 건너뜁니다. 해당 경로를 다시 돌 수 있습니다.");
        return records;
    }

    function inspect(path) {
        const data = JSON.parse(pathingScript.readTextSync(path).replace(/^\uFEFF/, ""));
        if (!data.info || !Array.isArray(data.positions) || !data.positions.length) throw new Error("경로 내용이 비어 있습니다.");
        if (data.info.bgi_version && specialtyGather.requiresNewVersion(data.info.bgi_version)) return { newer: true };
        const actions = new Set(data.positions.map(point => point.action));
        // 일부 경로는 채집 동작 대신 간이 전략에서 캐릭터를 이름으로 부른다.
        // 한 지점에 여러 이름이 있으면 그중 한 명이 동작할 수 있어야 한다.
        const namedActions = data.positions.filter(point => point.action === "combat_script")
            .map(point => String(point.action_params || "").split(/[;；\r\n]/)
                .map(command => command.trim().match(/^([\u3400-\u9fff]+)\s+/)?.[1]).filter(Boolean))
            .filter(names => names.length);
        return { fight: actions.has("fight"), abilities: Object.keys(abilities).filter(action => actions.has(action)), namedActions };
    }

    function partyNeeded(route, party) {
        const members = party.join("\n");
        const missing = route.abilities.filter(action => !specialtyGather.supports(action, members)).map(action => abilities[action]);
        for (const names of route.namedActions) {
            if (!names.some(name => party.includes(name))) {
                missing.push(names.map(name => avatarNames[name] || "지정 캐릭터").join(" 또는 "));
            }
        }
        return [...new Set(missing)].join(", ");
    }

    let done = 0;
    let skipped = 0;
    let failed = 0;
    let estimated = 0;
    let unknownCount = 0;
    const quantities = new Map();

    try {
        const target = limit("targetCount", "목표 개수");
        const minutes = limit("timeLimitMinutes", "시간 제한");
        const materials = JSON.parse(file.readTextSync("materials.json"));
        const selected = getSelection(materials);
        if (!selected.length) {
            throw new Error("작업 설정에서 채집할 재료를 골라 주세요.");
        }

        for (const material of selected) {
            if (material.note) log.info("{Material} · {Note}", material.name, material.note);
        }

        const hasIndex = pathingScript.isFile(indexPath);
        const index = hasIndex ? pathingScript.readTextSync(indexPath).split(/\r?\n/).map(line => line.trim()).filter(Boolean) : [];
        if (!index.length) log.warn("설치 경로 목록이 없습니다. 빠진 경로까지 확인하려면 ‘스크립트_받기.cmd’를 실행해 주세요.");
        const records = readCooldown();
        const skipFight = settings.fightRoutes !== "돌기";
        const skipAbility = settings.abilityRoutes === "건너뛰기";
        let party;
        const queue = [];
        let missing = 0;
        let hasInstalledRoute = false;
        for (const material of selected) {
            if (token.isCancellationRequested) return;
            const files = index.length ? index.filter(path => path.startsWith(material.path + "/")) : listLocal(material.path);
            const paths = [...new Set(files.filter(path => /\.json$/i.test(path)))].sort();
            if (!paths.length) {
                log.warn("{Material} · 채집 경로가 없습니다.", material.name);
                missing++;
            }
            const candidates = [];
            const partyWarnings = new Set();
            for (const path of paths) {
                if (token.isCancellationRequested) return;
                if (!pathingScript.isFile(path)) {
                    missing++;
                    skipped++;
                    continue;
                }
                hasInstalledRoute = true;
                if (path.slice(material.path.length + 1).startsWith("2. 低成功率")) continue;
                try {
                    const route = inspect(path);
                    if (route.newer || (route.fight && skipFight)
                        || (skipAbility && (route.abilities.length || route.namedActions.length))) {
                        skipped++;
                        if (route.newer) log.warn("{Material} · 더 높은 BetterGI 버전이 필요한 경로를 건너뜁니다.", material.name);
                        continue;
                    }
                    if (route.abilities.length || route.namedActions.length) {
                        if (!party) {
                            try {
                                party = Array.from(getAvatars());
                            } catch {
                                party = [];
                            }
                        }
                        const warning = party.length ? partyNeeded(route, party) : "파티를 읽지 못했습니다";
                        if (warning) {
                            partyWarnings.add(warning);
                            skipped++;
                            continue;
                        }
                    }
                    candidates.push({ path, material: material.name, count: estimate(path) });
                } catch {
                    skipped++;
                    log.warn("{Material} · 읽을 수 없는 채집 경로를 건너뜁니다.", material.name);
                }
            }
            if (partyWarnings.size) {
                log.warn("{Material} · 파티 조건을 충족하지 못한 경로를 건너뜁니다 ({Ability}).", material.name, [...partyWarnings].join(", "));
            }
            // 재생성 기록은 묶음을 고른 뒤 적용한다. 대기 중인 경로의 다른 판본을 다시 돌지 않는다.
            for (const route of chooseRoutes(material, candidates)) {
                if (specialtyGather.hasCompleted(route.path)) {
                    recordSuccess(route);
                } else if (settings.ignoreCooldown !== true && records.has(route.path)) {
                    skipped++;
                } else {
                    queue.push(route);
                }
            }
        }
        function recordSuccess(route) {
            quantities.set(route.material, (quantities.get(route.material) || 0) + route.count);
            done++;
            estimated += route.count;
            if (!route.count) unknownCount++;
        }

        if (!hasInstalledRoute) {
            throw new Error("고른 재료의 채집 경로가 설치되어 있지 않습니다. 프로그램 폴더에서 ‘스크립트_받기.cmd’를 실행해 주세요.");
        }
        if (missing) log.warn("채집 경로가 없는 항목이 {Count}개입니다. ‘스크립트_받기.cmd’를 실행해 주세요.", missing);
        if (!queue.length) {
            log.info("지금 돌 수 있는 채집 경로가 없습니다. 재생성 대기와 경로 설정을 확인해 주세요.");
            return;
        }

        const total = queue.length;
        let consecutiveFailures = 0;
        let autoPick = false;
        for (const [i, route] of queue.entries()) {
            if (token.isCancellationRequested) return;
            if (minutes && specialtyGather.elapsedMinutes >= minutes) {
                skipped += total - i;
                log.info("시간 제한에 도달해 채집을 마칩니다.");
                break;
            }
            const amount = quantities.get(route.material) || 0;
            if (target && amount >= target) {
                skipped++;
                continue;
            }
            if (token.isCancellationRequested) return;
            if (!autoPick) {
                dispatcher.addTimer(new RealtimeTimer("AutoPick"));
                autoPick = true;
            }
            // 한국어판: Service/Ui/RunProgress.cs의 파서가 이 진행 로그를 읽는다.
            log.info("특산물 채집 경로 {Path}/{Total}", i + 1, total);
            log.info("{Material} 채집 중", route.material);

            let success = false;
            const startedAt = Date.now();
            try {
                success = (await pathingScript.runFileFromUser(route.path)) === true;
            } catch {
                // 취소된 실행은 다음 경로로 넘기지 않는다.
            } finally {
                specialtyGather.elapsedMinutes += Math.max(0, Date.now() - startedAt) / 60000;
            }
            if (token.isCancellationRequested) return;
            if (success) {
                const stored = file.writeTextSync(recordPath, "\n" + JSON.stringify({ path: route.path, at: Date.now() }) + "\n", true);
                specialtyGather.complete(route.path);
                recordSuccess(route);
                consecutiveFailures = 0;
                if (!stored) {
                    skipped += total - i - 1;
                    throw new Error("채집 기록을 저장하지 못해 여기서 멈춥니다.");
                }
                if (target && amount < target && amount + route.count >= target) {
                    log.info("{Material} · 목표 개수에 도달했습니다(추정 {Count}개).", route.material, amount + route.count);
                }
            } else {
                failed++;
                consecutiveFailures++;
                log.warn("{Material} · 경로를 끝내지 못했습니다.", route.material);
                if (consecutiveFailures >= 3) {
                    skipped += total - i - 1;
                    throw new Error("채집 경로가 3번 연속 실패해 여기서 멈춥니다.");
                }
            }
        }
    } finally {
        log.info("특산물 채집 결과 · 돈 경로 {Done} · 건너뜀 {Skipped} · 실패 {Failed} · 추정 {Count}개", done, skipped, failed, estimated);
        if (unknownCount) log.info("추정 개수에서 제외한 경로 · 개수 표기 없음 {Count}개", unknownCount);
    }
})();
