// 한국어판: 프로그램의 알림 설정(디스코드 등)으로 메시지를 보낸다. 보내지 못해도 설정 그룹은 계속한다.
(async function () {
    const message = String(settings.message || "").trim();
    if (!message) {
        throw new Error("보낼 메시지를 써 주세요");
    }

    notification.send(message);
})();
