using System.Collections.Generic;
using System.Threading.Tasks;
using Screenbox.Core.Models;

namespace Screenbox.Core.Services;

/// <summary>
/// Saves the owner's video categories. Durable user data: it survives restarts, updates and schema changes.
/// </summary>
public interface IFolderCategoryStore
{
    /// <summary>Lists every category in the owner's order, each with the folders in it.</summary>
    Task<List<FolderCategoryDto>> ListFolderCategoriesAsync();

    /// <summary>
    /// Adds or updates a category and makes its folders exactly <see cref="FolderCategoryDto.FolderPaths"/>,
    /// taking those folders out of any other category.
    /// </summary>
    Task SaveFolderCategoryAsync(FolderCategoryDto category);

    /// <summary>Puts one folder in a category, or takes it out of its category when <paramref name="categoryId"/> is null.</summary>
    Task SetFolderCategoryAsync(string folderPath, string? categoryId);

    /// <summary>Deletes a category. Its folders go back to having none.</summary>
    Task DeleteFolderCategoryAsync(string id);

    /// <summary>Saves the order of the categories.</summary>
    Task SetFolderCategoryOrderAsync(IReadOnlyList<string> idsInOrder);

    /// <summary>Saves whether a category's section is collapsed.</summary>
    Task SetFolderCategoryCollapsedAsync(string id, bool isCollapsed);
}
