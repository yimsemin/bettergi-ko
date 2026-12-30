// 한국어판: 게임을 끄고 PC를 절전모드로 둔다.
(async function () {
    log.info("[컴퓨터 절전] 10초 뒤 게임을 끄고 절전모드로 들어갑니다. 취소하려면 정지 단축키를 누르세요.");
    await sleep(10000);
    systemActions.Sleep();
})();
