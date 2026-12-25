// 한국어판: 속세의 주전자 보상을 받는다.
(async function () {
    try {
        await genshin.returnMainUi();
        const result = await dailyRewards.ClaimSereniteaPot();
        // 원본은 보상을 실제로 받았는지 확인하지 않는다.
        if (result) log.info(`[속세의 주전자 보상] ${result}`);
        await genshin.returnMainUi();
    } catch (error) {
        // 정지했거나 게임 연결이 끊긴 것은 실패로 알리지 않는다.
        const message = String((error && error.message) || error);
        if (!dispatcher.getLinkedCancellationToken().IsCancellationRequested && !/取消自动任务|游戏运行环境已停止/.test(message)) {
            notification.error(`속세의 주전자 보상 실패: ${message}`);
            // 다음 작업이 열린 화면에서 시작하지 않게 한다.
            await genshin.returnMainUi();
        }
        throw error;
    }
})();
