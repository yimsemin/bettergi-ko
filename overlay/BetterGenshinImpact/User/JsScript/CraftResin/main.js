// 한국어판: 합성대에서 농축 레진을 만든다.
(async function () {
    try {
        await genshin.returnMainUi();
        // 원본이 쓰는 나라 이름. 이 이름으로 길 파일을 찾는다.
        const COUNTRIES = { "폰타인": "枫丹", "몬드": "蒙德", "리월": "璃月", "이나즈마": "稻妻", "수메르": "须弥", "노드크라이": "挪德卡莱" };
        // 원본에 합성대로 가는 길이 없는 나라는 폰타인에서 만든다.
        const chosen = ["수메르", "노드크라이"].includes(settings.country) ? "폰타인" : settings.country;
        const result = await dailyRewards.CraftCondensedResin(COUNTRIES[chosen] || COUNTRIES["폰타인"], Number(settings.craftCount) || 1);
        if (result) log.info(`[농축 레진 합성] ${result}`);
        await genshin.returnMainUi();
    } catch (error) {
        // 정지했거나 게임 연결이 끊긴 것은 실패로 알리지 않는다.
        const message = String((error && error.message) || error);
        if (!dispatcher.getLinkedCancellationToken().IsCancellationRequested && !/取消自动任务|游戏运行环境已停止/.test(message)) {
            notification.error(`농축 레진 합성 실패: ${message}`);
            // 다음 작업이 열린 화면에서 시작하지 않게 한다.
            await genshin.returnMainUi();
        }
        throw error;
    }
})();
