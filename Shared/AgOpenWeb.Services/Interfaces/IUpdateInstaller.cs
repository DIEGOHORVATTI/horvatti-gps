// AgOpenWeb
// Copyright (C) 2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

using System;
using AgOpenWeb.Models;

namespace AgOpenWeb.Services.Interfaces;

/// <summary>How this head puts a downloaded release in place of itself. A head without one has no updates.</summary>
public interface IUpdateInstaller
{
    /// <summary>The release file this installation is replaced with; null when it can't replace itself (a folder
    /// unpacked by hand, a daemon): the operator is then only told of the new version.</summary>
    string? AssetName { get; }

    /// <summary>Start installing <paramref name="path"/>, a file whose checksum was just verified. What the operator
    /// must know (a permission to give, a refusal) goes to <paramref name="tell"/>, from any thread. Called on a
    /// thread pool thread.</summary>
    void Install(string path, Action<OperatorText> tell);
}
