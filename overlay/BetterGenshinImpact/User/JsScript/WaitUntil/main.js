// 한국어판: 실행된 때의 시각(PC 시각)을 보고 기다릴지, 바로 넘어갈지, 그룹을 마칠지 정한다.
(async function () {
    const text = String(settings.until || "1:10").replace("：", ":").trim();
    const match = /^(\d{1,2}):(\d{2})$/.exec(text);
    if (!match || Number(match[1]) > 23 || Number(match[2]) > 59) {
        throw new Error(`기다릴 시각을 1:10처럼 써 주세요: ${text}`);
    }

    const limitText = String(settings.maxMinutes || "60").trim();
    const limit = Number(limitText);
    if (!Number.isFinite(limit) || limit <= 0) {
        throw new Error(`최대 대기 시간을 분 단위 숫자로 써 주세요: ${limitText}`);
    }

    const report = (message) => {
        log.info(message);
        if (settings.notify !== false) {
            notification.send(groupControl.Name ? `${groupControl.Name}: ${message}` : message);
        }
    };
    const at = (dayOffset) => {
        const time = new Date();
        time.setDate(time.getDate() + dayOffset);
        time.setHours(Number(match[1]), Number(match[2]), 0, 0);
        return time.getTime();
    };

    const now = Date.now();
    const target = at(0) > now ? at(0) : at(1);
    const previous = at(0) > now ? at(-1) : at(0);
    const minutes = Math.ceil((target - now) / 60000);

    // 앞 작업이 늦게 끝나 시각을 조금 넘긴 경우
    if (now - previous <= limit * 60000) {
        report(`${text}이 이미 지나 기다리지 않고 다음 작업으로 넘어갑니다`);
        return;
    }

    if (minutes > limit) {
        if (settings.whenFar === "다음 작업으로 넘어가기") {
            report(`${text}까지 ${minutes}분 남아 기다리지 않고 다음 작업으로 넘어갑니다`);
        } else {
            report(`작업이 일찍 끝나 여기서 마칩니다 (${text}까지 ${minutes}분 남음)`);
            groupControl.Finish();
        }
        return;
    }

    report(`${text}까지 ${minutes}분 기다립니다`);
    let remaining;
    while ((remaining = target - Date.now()) > 0) {
        await sleep(Math.min(remaining, 30000));
    }
    log.info(`${text}이 되어 다음 작업으로 넘어갑니다`);
})();
