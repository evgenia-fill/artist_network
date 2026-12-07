import { changedOperations, editSteps } from './operations.js';
import { mockMode, json, request } from './api.js';
import { getGallery, getProfile } from './socialApi.js';

export { mockMode } from './api.js';
export const maxUploadBytes = 10 * 1024 * 1024;

const imagesPath = '/api/images';
const imagePath = (id) => `${imagesPath}/${encodeURIComponent(id)}`;

function toVersion({id, number, operation, createdAt}) {
    return {id, number, operation, operations: {}, created_at: createdAt};
}

function toProject(id, ownerId, versions, current, isPrivate) {
    return {
        id,
        ownerId,
        isPrivate,
        currentVersionId: current.id,
        versions,
        image: {
            id,
            image_link: `${imagesPath}/${encodeURIComponent(id)}/file?v=${current.id}`,
            size: current.size,
            width: current.width,
            height: current.height,
        },
    };
}

function withVersion(project, current) {
    const version = toVersion(current);

    const versions = [
        ...project.versions.filter((item) => item.id !== version.id),
        version,
    ];

    return {
        ...project,
        currentVersionId: current.id,
        versions,
        image: {
            ...project.image,
            id: project.id,
            image_link: `${imagesPath}/${encodeURIComponent(project.id)}/file?v=${current.id}`,
            size: current.size,
            width: current.width,
            height: current.height,
        },
    };
}

export async function loadProject(id, ownerId, signal) {
    const [versions, { isPrivate }] = await Promise.all([
        request(`${imagePath(id)}/versions`, { signal }),
        request(`${imagePath(id)}/visibility`, { signal }),
    ]);
    const current = versions.find((version) => version.isCurrent) ?? versions[0];
    if (!current) throw new Error('История версий недоступна');
    return toProject(id, ownerId, versions.map(toVersion), current, isPrivate);
}

export async function loadEditor(signal) {
    if (mockMode) return request('/api/editor', { signal });

    const user = await getProfile(signal);
    const projects = [];
    for (let page = 1; ; page += 1) {
        const gallery = await getGallery(user.id, page, signal);
        for (const { id, currentVersion, isPrivate } of gallery.items) {
            projects.push(toProject(id, user.id, [toVersion(currentVersion)], currentVersion, isPrivate));
        }
        if (page * gallery.pageSize >= gallery.totalCount) break;
    }
    if (projects.length) projects[0] = await loadProject(projects[0].id, user.id, signal);

    return { user, projects, friends: [] };
}


export async function uploadImage(file, ownerId, isPrivate) {
    if (file.size < 1 || file.size > maxUploadBytes) {
        throw new Error('Размер файла должен быть от 1 байта до 10 МиБ (10 485 760 байт)');
    }

    const body = new FormData();
    body.append('file', file);
    body.append('isPrivate', String(isPrivate));
    const {imageId, version} = await request(imagesPath, {method: 'POST', body});
    return toProject(imageId, ownerId, [toVersion(version)], version, isPrivate);
}

export async function setProjectVisibility(project, isPrivate) {
    const path = mockMode
        ? `/api/editor/projects/${encodeURIComponent(project.id)}/visibility`
        : `${imagePath(project.id)}/visibility`;
    const visibility = await request(path, json('PUT', { isPrivate }));
    return { ...project, isPrivate: visibility.isPrivate };
}

export async function saveVersion(project, operations) {
    if (mockMode) {
        return request(
            `/api/editor/projects/${encodeURIComponent(project.id)}/versions`,
            json('POST', {
                operations: changedOperations(operations),
            })
        );
    }

    const steps = editSteps(operations);
    if (!steps.length) return project;

    if (steps.length === 1) {
        const [{ type, ...body }] = steps;
        const version = await request(`${imagePath(project.id)}/${type}`, json('POST', body));
        return withVersion(project, version);
    }

    const result = await request(
        `${imagesPath}/batch/apply-template`,
        json('POST', {
            imageIds: [project.id],
            steps,
        })
    );

    if (!Array.isArray(result) || !result[0]?.version) {
        throw new Error('Сервер не вернул сохранённую версию изображения');
    }

    return withVersion(project, result[0].version);
}

export async function restoreVersion(project, versionId) {
    const prefix = mockMode ? '/api/editor/projects' : imagesPath;
    const result = await request(
        `${prefix}/${encodeURIComponent(project.id)}/versions/${encodeURIComponent(versionId)}/restore`,
        {method: 'POST'},
    );
    return mockMode ? result : withVersion(project, result);
}

export async function resetImage(project) {
    const version = await request(`${imagesPath}/${encodeURIComponent(project.id)}/reset`, {method: 'POST'});
    return withVersion(project, version);
}

export function setProjectLike(projectId, liked) {
    return request(`/api/editor/projects/${encodeURIComponent(projectId)}/like`, {
        method: liked ? 'PUT' : 'DELETE',
    });
}
