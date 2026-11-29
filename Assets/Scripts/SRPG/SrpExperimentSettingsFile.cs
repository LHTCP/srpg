using System;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// 실험 설정 파일(srpg-settings.json) 위치 찾기, 읽기, 템플릿 쓰기(13차). 내용 검증은 <see cref="SrpExperimentSettingsReader"/>가 한다.
/// 위치: <see cref="Application.dataPath"/>의 상위 폴더. 빌드에서는 실행 파일 옆(SRPG_Data의 상위), 에디터에서는 프로젝트 루트(Assets의 상위)다.
/// 그 폴더에 파일이 없고 쓸 수도 없으면 <see cref="Application.persistentDataPath"/>를 대신 쓴다.
/// 파일이 없으면 기본값 템플릿을 써 준다. 파일에 다시 쓰는 기능(로비 버튼 값 저장)은 두지 않는다.
/// </summary>
public static class SrpExperimentSettingsFile
{
    public const string FileName = "srpg-settings.json";

    /// <summary>기본 위치: 실행 파일 옆(빌드) 또는 프로젝트 루트(에디터).</summary>
    public static string PrimaryDirectory
    {
        get
        {
            try
            {
                var parent = Directory.GetParent(Application.dataPath);
                return parent != null ? parent.FullName : Application.dataPath;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    /// <summary>대체 위치: 기본 위치에 쓸 수 없을 때.</summary>
    public static string FallbackDirectory => Application.persistentDataPath;

    /// <summary>기본 위치와 대체 위치에서 설정 파일을 읽는다.</summary>
    public static SrpExperimentSettingsLoadResult Load()
    {
        return Load(PrimaryDirectory, FallbackDirectory);
    }

    /// <summary>
    /// 기본 위치 → 대체 위치 순으로 있는 파일을 읽는다. 둘 다 없으면 기본 위치(안 되면 대체 위치)에 템플릿을 쓰고 기본값을 쓴다.
    /// 읽기 오류는 전부 기본값과 오류로 돌려주며 예외를 던지지 않는다.
    /// </summary>
    public static SrpExperimentSettingsLoadResult Load(string primaryDirectory, string fallbackDirectory)
    {
        string primaryPath = CombineOrNull(primaryDirectory);
        string fallbackPath = CombineOrNull(fallbackDirectory);

        if (Exists(primaryPath))
            return Read(primaryPath, usedFallback: false);
        if (Exists(fallbackPath))
            return Read(fallbackPath, usedFallback: true);

        var result = new SrpExperimentSettingsLoadResult();
        string template = SrpExperimentSettingsReader.BuildTemplate(SrpExperimentSettings.CreateDefault());
        string primaryError = null;
        if (TryWrite(primaryPath, template, out primaryError))
        {
            result.path = primaryPath;
            result.templateCreated = true;
            return result;
        }
        if (TryWrite(fallbackPath, template, out string fallbackError))
        {
            result.path = fallbackPath;
            result.templateCreated = true;
            result.usedFallbackLocation = true;
            result.warnings.Add($"실행 파일 옆에 설정 파일을 쓰지 못해 대체 위치에 썼습니다({primaryError}).");
            return result;
        }
        result.warnings.Add($"설정 파일 템플릿을 쓰지 못했습니다({primaryError ?? fallbackError}). 기본값을 씁니다.");
        return result;
    }

    static SrpExperimentSettingsLoadResult Read(string path, bool usedFallback)
    {
        SrpExperimentSettingsLoadResult result;
        try
        {
            result = SrpExperimentSettingsReader.Parse(File.ReadAllText(path, Encoding.UTF8));
        }
        catch (Exception e)
        {
            result = new SrpExperimentSettingsLoadResult
            {
                error = $"설정 파일을 읽지 못했습니다({e.GetType().Name}: {e.Message}). 전부 기본값을 씁니다.",
            };
        }
        result.path = path;
        result.usedFallbackLocation = usedFallback;
        return result;
    }

    static bool TryWrite(string path, string content, out string error)
    {
        error = null;
        if (path == null)
        {
            error = "경로 없음";
            return false;
        }
        try
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            File.WriteAllText(path, content, new UTF8Encoding(false));
            return true;
        }
        catch (Exception e)
        {
            error = $"{e.GetType().Name}: {e.Message}";
            return false;
        }
    }

    static bool Exists(string path)
    {
        try
        {
            return path != null && File.Exists(path);
        }
        catch (Exception)
        {
            return false;
        }
    }

    static string CombineOrNull(string directory)
    {
        if (string.IsNullOrEmpty(directory))
            return null;
        try
        {
            return Path.Combine(directory, FileName);
        }
        catch (Exception)
        {
            return null;
        }
    }
}
