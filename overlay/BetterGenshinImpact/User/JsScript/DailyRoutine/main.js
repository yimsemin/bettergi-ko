// 한국어판: 매일 받는 보상을 차례로 처리한다. 한 단계가 실패해도 다음으로 가고, 끝에 실패한 단계를 알린다.
(async function () {
    // 원본이 쓰는 나라 이름. 이 이름으로 길 파일을 찾는다.
    const COUNTRIES = { "폰타인": "枫丹", "몬드": "蒙德", "리월": "璃月", "이나즈마": "稻妻", "수메르": "须弥", "노드크라이": "挪德卡莱" };
    // 원본에 합성대로 가는 길이 없는 나라
    const NO_CRAFTING_BENCH = ["수메르", "노드크라이"];
    const country = COUNTRIES[settings.country] ? settings.country : "폰타인";
    const failed = [];
    const finished = [];

    // 정지했거나 게임 연결이 끊겼으면 단계의 실패로 세지 않고 스크립트를 끝낸다.
    function isStopped(error) {
        return dispatcher.getLinkedCancellationToken().IsCancellationRequested
            || /取消自动任务|游戏运行环境已停止/.test(String(error && error.message));
    }

    // action은 실패하면 예외를 던진다. 돌려준 글은 결과 옆에 적는다.
    async function step(name, action) {
        log.info(`[매일 하는 일] ${name} 시작`);
        try {
            await genshin.returnMainUi();
            const note = await action();
            finished.push(typeof note === "string" && note ? `${name}(${note})` : name);
        } catch (error) {
            if (isStopped(error)) {
                throw error;
            }
            const reason = String((error && error.message) || error);
            log.error(`[매일 하는 일] ${name} 실패: ${reason}`);
            // 원본의 중국어 이유는 로그에만 남긴다.
            failed.push(/[가-힣]/.test(reason) ? `${name}(${reason})` : name);
        }
    }

    if (settings.guild !== false) {
        // 일일 의뢰 보상의 호감도가 이 파티에 가도록 먼저 바꾼다.
        const partyName = String(settings.partyName || "").trim();
        if (partyName) {
            await step("호감도 파티 전환", async () => {
                const reason = await partySwitch.TrySwitchTo(partyName);
                if (reason) {
                    throw new Error(reason);
                }
            });
        }
        // 모험가 길드 작업도 탐사 포인트를 받지만 실패를 알려 주지 않으므로 따로 먼저 받는다.
        await step("탐사 포인트", () => dailyRewards.ClaimEncounterPoints());
        await step("일일 의뢰 보상과 탐사 파견", () => genshin.goToAdventurersGuild(COUNTRIES[country]));
    }

    const craftCount = Number(settings.craftCount);
    if (craftCount >= 1) {
        const bench = NO_CRAFTING_BENCH.includes(country) ? "폰타인" : country;
        await step("농축 레진 합성", () => dailyRewards.CraftCondensedResin(COUNTRIES[bench], craftCount));
    }

    // 앞 단계에서 채운 기행 임무까지 받도록 뒤에 둔다.
    if (settings.battlePass !== false) {
        await step("기행 보상", () => dailyRewards.ClaimBattlePass());
    }

    if (settings.mail === true) {
        await step("우편", () => dailyRewards.ClaimMail());
    }

    if (settings.sereniteaPot !== false) {
        await step("속세의 주전자 보상", () => dailyRewards.ClaimSereniteaPot());
    }

    await genshin.returnMainUi();

    if (finished.length > 0) {
        // 원본은 보상을 실제로 받았는지 확인하지 않으므로 받았다고 적지 않는다.
        log.info(`[매일 하는 일] 오류 없이 끝난 단계: ${finished.join(", ")}. 보상을 실제로 받았는지는 확인하지 않습니다`);
    }
    if (failed.length > 0) {
        const message = `매일 하는 일에서 실패한 단계: ${failed.join(", ")}`;
        notification.error(message);
        // 홈에 실패로 보이게 한다. 그룹의 다음 작업은 이어진다.
        throw new Error(message);
    }
})();
