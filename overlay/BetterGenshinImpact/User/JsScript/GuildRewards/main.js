// 한국어판: 모험가 길드에서 일일 의뢰 보상을 받고 탐사 파견을 보낸다.
(async function () {
    try {
        await genshin.returnMainUi();
        // 원본이 쓰는 나라 이름. 이 이름으로 길 파일을 찾는다.
        const COUNTRIES = { "폰타인": "枫丹", "몬드": "蒙德", "리월": "璃月", "이나즈마": "稻妻", "수메르": "须弥", "노드크라이": "挪德卡莱" };
        // 일일 의뢰 보상의 호감도가 이 파티에 가도록 먼저 바꾼다. 바꾸지 못해도 보상은 받는다.
        const partyName = String(settings.partyName || "").trim();
        const reason = partyName ? await partySwitch.TrySwitchTo(partyName) : "";
        await genshin.goToAdventurersGuild(COUNTRIES[settings.country] || COUNTRIES["폰타인"]);
        if (reason) throw new Error(`호감도 파티로 바꾸지 못함(${reason})`);
        await genshin.returnMainUi();
    } catch (error) {
        // 정지했거나 게임 연결이 끊긴 것은 실패로 알리지 않는다.
        const message = String((error && error.message) || error);
        if (!dispatcher.getLinkedCancellationToken().IsCancellationRequested && !/取消自动任务|游戏运行环境已停止/.test(message)) {
            notification.error(`일일 의뢰 보상과 탐사 파견 실패: ${message}`);
            // 다음 작업이 열린 화면에서 시작하지 않게 한다.
            await genshin.returnMainUi();
        }
        throw error;
    }
})();
