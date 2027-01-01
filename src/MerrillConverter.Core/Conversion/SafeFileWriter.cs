namespace MerrillConverter.Core.Conversion;

/// <summary>
/// Writes a target file safely (section 8.4 of the architecture
/// documentation, SRS-JOB-008, SRS-JOB-012, SRS-JOB-016, SRS-JOB-017): under
/// a temporary name in its target directory, renamed to its final name when it
/// is complete.
/// </summary>
public static class SafeFileWriter
{
    /// <summary>The extension of the temporary file.</summary>
    public const string TemporaryExtension = ".tmp";

    /// <summary>The longest name of a file that Windows allows.</summary>
    private const int MaxNameLength = 255;

    /// <summary>
    /// The number of bytes that are brought to the disk at once (8 MB). A
    /// cancel waits for one such part at most; smaller parts make the writing slower.
    /// </summary>
    public const int PartLength = 8 << 20;

    // The errors ERROR_FILE_EXISTS and ERROR_ALREADY_EXISTS of Windows.
    private const int FileExists = unchecked((int)0x80070050), AlreadyExists = unchecked((int)0x800700B7);

    /// <summary>
    /// Writes a file and replaces an existing one, as
    /// <see cref="Write(TargetFile, Action{Stream}, CancellationToken)"/> does.
    /// </summary>
    /// <param name="targetPath">The final path of the file.</param>
    /// <param name="writeContent">Writes the content into the stream it gets.</param>
    /// <param name="cancellationToken">Checked before the file is created, while it is written and before it is renamed.</param>
    public static void Write(string targetPath, Action<Stream> writeContent, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(targetPath);
        Write(new TargetFile(targetPath), writeContent, cancellationToken);
    }

    /// <summary>
    /// Writes a file. Missing directories of the target path are created
    /// (SRS-JOB-008). The content is written by
    /// <paramref name="writeContent"/> into a temporary file
    /// <c>&lt;final name&gt;.&lt;random&gt;.tmp</c> beside the target file;
    /// when it is complete, the temporary file is renamed to the final name
    /// (SRS-JOB-012). Only when <paramref name="target"/> says so it replaces
    /// an existing file there; otherwise the file gets the first of the other
    /// paths that is free, or it is not kept (SRS-JOB-010). After a failure or a
    /// cancel the temporary file is deleted and an existing file stays as it
    /// was (SRS-JOB-016, SRS-JOB-017).
    /// </summary>
    /// <param name="target">The final path of the file and what happens when a file exists there.</param>
    /// <param name="writeContent">
    /// Writes the content into the stream it gets, from the first byte to the
    /// last; the stream cannot be read or positioned. Its exceptions are passed on.
    /// </param>
    /// <param name="cancellationToken">
    /// Checked before the file is created, before each part of the content is
    /// written or brought to the disk, and before the file is renamed.
    /// </param>
    /// <returns>The path under which the file was written; <see langword="null"/> when a file exists and it was not written.</returns>
    /// <exception cref="ConversionException">
    /// With the cause <see cref="CauseCode.WriteFailed"/> when the file
    /// system refuses a directory, the file or the renaming, or reports an
    /// error while the content is written; its message is the message of
    /// Windows (SRS-JOB-020).
    /// </exception>
    /// <exception cref="OperationCanceledException">The write was cancelled.</exception>
    public static string? Write(TargetFile target, Action<Stream> writeContent, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(writeContent);
        cancellationToken.ThrowIfCancellationRequested();

        string finalPath = Path.GetFullPath(target.Path);
        string directory = Path.GetDirectoryName(finalPath)
            ?? throw new ArgumentException("The target path names no file.", nameof(target));
        string temporaryPath = Path.Combine(
            directory,
            TemporaryName(Path.GetFileName(finalPath)));

        bool temporaryFileExists = false;
        try
        {
            Directory.CreateDirectory(directory);
            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                temporaryFileExists = true;
                using (var parts = new PartwiseFlushedStream(stream, () => stream.Flush(flushToDisk: true), PartLength, cancellationToken))
                {
                    writeContent(parts);
                }

                cancellationToken.ThrowIfCancellationRequested();
                stream.Flush(flushToDisk: true);
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (target.ReplacesExisting)
            {
                File.Move(temporaryPath, finalPath, overwrite: true);
                temporaryFileExists = false;
                return finalPath;
            }

            foreach (string path in (target.OtherPaths ?? []).Prepend(finalPath))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (MoveUnlessFileExists(temporaryPath, path))
                {
                    temporaryFileExists = false;
                    return path;
                }
            }

            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ConversionException(CauseCode.WriteFailed, ex.Message, ex);
        }
        finally
        {
            if (temporaryFileExists)
            {
                DeleteTemporaryFile(temporaryPath);
            }
        }
    }

    /// <summary>
    /// Renames the temporary file unless a file has the name already. Windows
    /// checks that in the same step; asking before would leave a gap.
    /// </summary>
    private static bool MoveUnlessFileExists(string temporaryPath, string path)
    {
        try
        {
            File.Move(temporaryPath, path, overwrite: false);
            return true;
        }
        catch (IOException ex) when (ex.HResult is FileExists or AlreadyExists && !Directory.Exists(path))
        {
            return false;
        }
    }

    /// <summary>
    /// The name of the final file, a dot, 32 hexadecimal digits and the
    /// extension of a temporary file. A long name is cut off, so that the
    /// whole is not longer than Windows allows (255 characters).
    /// </summary>
    private static string TemporaryName(string finalName)
    {
        string end = $".{Guid.NewGuid():N}{TemporaryExtension}";
        return finalName[..Math.Min(finalName.Length, MaxNameLength - end.Length)] + end;
    }

    private static void DeleteTemporaryFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Nothing more can be done; the result of the file already says
            // why it was not written.
        }
    }
}
