// 한국어판: 정한 시각(PC 시각)까지 기다린다. 남은 시간이 한도보다 길면 기다리지 않는다.
(async function () {
    const text = String(settings.until || "1:10").replace("：", ":").trim();
    const match = /^(\d{1,2}):(\d{2})$/.exec(text);
    if (!match || Number(match[1]) > 23 || Number(match[2]) > 59) {
        throw new Error(`기다릴 시각을 1:10처럼 써 주세요: ${text}`);
    }

    const limitText = String(settings.maxMinutes || "180").trim();
    const limit = Number(limitText);
    if (!Number.isFinite(limit) || limit <= 0) {
        throw new Error(`최대 대기 시간을 분 단위 숫자로 써 주세요: ${limitText}`);
    }

    const target = new Date();
    target.setHours(Number(match[1]), Number(match[2]), 0, 0);
    if (target.getTime() <= Date.now()) {
        target.setDate(target.getDate() + 1);
    }

    const minutes = Math.ceil((target.getTime() - Date.now()) / 60000);
    if (minutes > limit) {
        log.info(`${text}까지 ${minutes}분 남아 최대 대기 시간(${limit}분)을 넘으므로 기다리지 않습니다`);
        return;
    }

    // 서 있는 동안 죽지 않게 옮긴 뒤 기다린다.
    if (settings.safePlace !== false) {
        await gameLanguageSwitch.MoveToSafePlace(false);
    }

    log.info(`${text}까지 ${Math.ceil((target.getTime() - Date.now()) / 60000)}분 기다립니다`);
    let remaining;
    while ((remaining = target.getTime() - Date.now()) > 0) {
        await sleep(Math.min(remaining, 30000));
    }
    log.info(`${text}이 되어 다음 작업으로 넘어갑니다`);
})();
