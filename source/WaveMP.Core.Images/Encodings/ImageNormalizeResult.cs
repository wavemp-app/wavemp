namespace WaveMP.Core.Images.Encodings;

/// <summary>
/// A picture written anew, or why it could not be.
/// </summary>
/// <param name="Status">What happened.</param>
/// <param name="Content">The new JPEG picture with <see cref="ImageNormalizeStatus.Normalized"/>.</param>
public sealed record ImageNormalizeResult(ImageNormalizeStatus Status, byte[]? Content = null);
