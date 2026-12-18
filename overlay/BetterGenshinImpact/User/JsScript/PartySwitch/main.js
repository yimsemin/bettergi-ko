// 한국어판: 파티 화면에서 이름을 읽어 파티를 바꾸고 확인한다. 못 바꾸면 설정 그룹을 멈춘다.
(async function () {
    await partySwitch.SwitchTo(settings.partyName || "");
})();
