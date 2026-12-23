// 한국어판: 화면 확인과 실패 처리는 프로그램(GameTask/KoreanGame)이 한다.
(async function () {
    await gameLanguageSwitch.SwitchTo(settings.language || "간체 중국어", settings.closeGameOnFail === true);
})();
