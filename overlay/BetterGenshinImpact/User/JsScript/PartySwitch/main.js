// 한국어판: 파티 화면에서 이름을 읽어 파티를 바꾸고 확인한다. 못 바꾸면 설정 그룹을 멈춘다.
// continueOnFail 을 켜면 멈추지 않고 이 작업만 실패로 알린다.
(async function () {
    const partyName = settings.partyName || "";
    if (!settings.continueOnFail) {
        await partySwitch.SwitchTo(partyName);
        return;
    }

    const reason = await partySwitch.TrySwitchTo(partyName);
    if (!reason) return;
    notification.error(`파티 전환 실패: ${reason}`);
    // 다음 작업이 열린 화면에서 시작하지 않게 한다.
    await genshin.returnMainUi();
    throw new Error(reason);
})();
