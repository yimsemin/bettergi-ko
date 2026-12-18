using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BetterGenshinImpact.Core.Config;
using BetterGenshinImpact.Core.Recognition.OCR;
using BetterGenshinImpact.Core.Recognition.OCR.Engine;
using BetterGenshinImpact.Core.Recognition.OCR.Paddle;
using BetterGenshinImpact.Core.Recognition.ONNX;
using BetterGenshinImpact.GameTask.Model.Area;
using Microsoft.Extensions.DependencyInjection;
using OpenCvSharp;

namespace BetterGenshinImpact.GameTask.KoreanGame;

// 한국어판: 화면 글자 읽기. 기본 글자 인식 모델은 한글을 읽지 못해 한국어 모델을 따로 연다.
internal static class KoreanScreenReader
{
    private static readonly object Gate = new();
    private static PaddleOcrService? _korean;

    private static PaddleOcrService KoreanOcr
    {
        get
        {
            lock (Gate)
            {
                if (_korean != null)
                {
                    return _korean;
                }

                var recognition = new BgiOnnxModel("PpOcrRecV5Korean",
                    @"Assets\Model\PaddleOCR\Rec\V5\korean_PP-OCRv5_mobile_rec_infer\slim.onnx");
                var modelType = PaddleOcrService.PaddleOcrModelType.Create(
                    BgiOnnxModel.PaddleOcrDetV6, OcrVersionConfig.PpOcrV6,
                    recognition, OcrVersionConfig.PpOcrV6 with { Name = "PP-OCRv5", AllowBatchPadding = false });
                var sessions = App.ServiceProvider.GetRequiredService<BgiOnnxSessionFactory>();
                // 설정의 추론 백엔드 전환(ncnn)은 내장 모델 전용이라 거치지 않는다.
                return _korean = new PaddleOcrService(modelType.Build(sessions), modelType);
            }
        }
    }

    // 화면의 roi(1920x1080 기준)를 읽는다. 결과 좌표도 1920x1080 기준이다.
    public static List<ScreenText> Read(ImageRegion capture, Rect roi1080, bool chinese = true, bool korean = true)
    {
        var scale = capture.Width / 1920.0;
        var roi = new Rect((int)(roi1080.X * scale), (int)(roi1080.Y * scale),
            (int)(roi1080.Width * scale), (int)(roi1080.Height * scale))
            .Intersect(new Rect(0, 0, capture.SrcMat.Width, capture.SrcMat.Height));
        using var crop = new Mat(capture.SrcMat, roi);

        var texts = new List<ScreenText>();
        if (chinese)
        {
            Add(texts, OcrFactory.Paddle.OcrResult(crop), roi, scale);
        }

        if (korean)
        {
            Add(texts, KoreanOcr.OcrResult(crop), roi, scale);
        }

        return texts;
    }

    public static List<ScreenText> ReadAll(ImageRegion capture) => Read(capture, new Rect(0, 0, 1920, 1080));

    private static void Add(List<ScreenText> texts, OcrResult result, Rect roi, double scale)
    {
        texts.AddRange(result.Regions.Select(region =>
        {
            var box = region.Rect.BoundingRect();
            return new ScreenText(region.Text, (roi.X + box.X) / scale, (roi.Y + box.Y) / scale,
                box.Width / scale, box.Height / scale);
        }));
    }

    // 판정에 실패한 화면을 log 폴더에 남긴다. UID가 찍힐 수 있으므로 저장소에 넣지 않는다.
    public static string SaveScreenshot(ImageRegion capture, string name)
    {
        var path = Global.Absolute($@"log\{name}.png");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        Cv2.ImEncode(".png", capture.SrcMat, out var bytes);
        File.WriteAllBytes(path, bytes);
        return path;
    }
}
