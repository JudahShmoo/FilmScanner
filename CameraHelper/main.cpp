#include "camera_helper.h"

#include <iostream>
#include <memory>
#include <cstring>
#include <fstream>
#include <vector>
#include <mutex>
#include <condition_variable>
#include <chrono>
#include <string>
#include <sys/mman.h>
#include <libcamera/libcamera.h>

class CameraSession {
public:
    CameraSession() : cm_(std::make_unique<libcamera::CameraManager>()) {}

    ~CameraSession() {
        close();
    }

    bool initialize() {
        int ret = cm_->start();
        if (ret) {
            std::cerr << "Failed to start camera manager: " << std::strerror(-ret) << std::endl;
            return false;
        }
        return true;
    }

    bool open() {
        auto rawCameras = cm_->cameras();
        if (rawCameras.empty()) {
            std::cerr << "No cameras found." << std::endl;
            return false;
        }

        camera_ = rawCameras[0];
        if (camera_->acquire()) {
            std::cerr << "Failed to acquire camera." << std::endl;
            return false;
        }

        auto config = camera_->generateConfiguration({ libcamera::StreamRole::Raw });
        if (!config || config->empty()) {
            std::cerr << "Failed to generate configuration." << std::endl;
            camera_->release();
            return false;
        }

        config->validate();
        if (camera_->configure(config.get()) < 0) {
            std::cerr << "Failed to configure camera." << std::endl;
            camera_->release();
            return false;
        }

        const auto& streamConfig = config->at(0);
        std::cout << "Raw stream format: " << streamConfig.pixelFormat.toString() << std::endl;
        std::cout << "Raw stream size: " << streamConfig.size.toString() << std::endl;
        std::cout << "Raw stream stride: " << streamConfig.stride << std::endl;

        allocator_ = std::make_unique<libcamera::FrameBufferAllocator>(camera_);
        stream_ = config->at(0).stream();
        if (allocator_->allocate(stream_) < 0) {
            std::cerr << "Failed to allocate frame buffers." << std::endl;
            camera_->release();
            return false;
        }

        // Connect using the object pointer and member function
        camera_->requestCompleted.connect(this, &CameraSession::requestComplete);

        if (camera_->start() < 0) {
            std::cerr << "Failed to start camera." << std::endl;
            close();
            return false;
        }

        std::cout << "Camera opened and ready for continuous capture." << std::endl;
        return true;
    }

    bool takePhoto(int photoIndex) {
        const auto& buffers = allocator_->buffers(stream_);
        if (buffers.empty()) {
            std::cerr << "No frame buffers are available." << std::endl;
            return false;
        }

        std::unique_ptr<libcamera::Request> request = camera_->createRequest();
        if (!request || request->addBuffer(stream_, buffers[0].get()) < 0) {
            std::cerr << "Failed to create request for photo " << photoIndex << std::endl;
            return false;
        }

        {
            std::lock_guard<std::mutex> lock(frameMutex_);
            frameCaptured_ = false;
            frameSaved_ = false;
            outputFilename_ = "photo_" + std::to_string(photoIndex) + ".raw";
        }

        if (camera_->queueRequest(request.get()) < 0) {
            std::cerr << "Failed to queue request for photo " << photoIndex << std::endl;
            return false;
        }

        std::unique_lock<std::mutex> lock(frameMutex_);
        if (!frameCondition_.wait_for(lock, std::chrono::seconds(3),
                                      [this] { return frameCaptured_; })) {
            std::cerr << "Timeout waiting for photo " << photoIndex << std::endl;
            return false;
        }

        if (!frameSaved_) {
            std::cerr << "Captured photo " << photoIndex << " but failed to save it." << std::endl;
            return false;
        }

        std::cout << "Successfully captured photo #" << photoIndex
                  << " to " << outputFilename_ << std::endl;
        return true;
    }

    void close() {
        if (camera_) {
            camera_->stop();
            camera_->requestCompleted.disconnect(this, &CameraSession::requestComplete);

            if (allocator_ && stream_) {
                allocator_->free(stream_);
            }
            allocator_.reset();
            camera_->release();
            camera_.reset();
        }

        if (cm_) {
            cm_->stop();
            cm_.reset();
        }
    }

private:
    bool saveRawFrame(libcamera::Request* request, const std::string& filename) {
        auto bufferIt = request->buffers().find(stream_);
        if (bufferIt == request->buffers().end()) {
            std::cerr << "Completed request did not contain the raw stream buffer." << std::endl;
            return false;
        }

        std::ofstream output(filename, std::ios::binary);
        if (!output) {
            std::cerr << "Failed to open " << filename << " for writing." << std::endl;
            return false;
        }

        const auto& buffer = bufferIt->second;
        for (const auto& plane : buffer->planes()) {
            void* mapped = mmap(nullptr, plane.length, PROT_READ, MAP_SHARED,
                                plane.fd.get(), plane.offset);
            if (mapped == MAP_FAILED) {
                std::cerr << "Failed to map a raw frame buffer plane." << std::endl;
                return false;
            }

            output.write(static_cast<const char*>(mapped),
                         static_cast<std::streamsize>(plane.length));
            munmap(mapped, plane.length);

            if (!output) {
                std::cerr << "Failed while writing " << filename << "." << std::endl;
                return false;
            }
        }

        return true;
    }

    void requestComplete(libcamera::Request* request) {
        bool saved = false;
        {
            std::lock_guard<std::mutex> lock(frameMutex_);
            if (request->status() == libcamera::Request::RequestComplete) {
                saved = saveRawFrame(request, outputFilename_);
            }
            frameSaved_ = saved;
            frameCaptured_ = true;
        }
        frameCondition_.notify_one();
    }

    std::unique_ptr<libcamera::CameraManager> cm_;
    std::shared_ptr<libcamera::Camera> camera_;
    std::unique_ptr<libcamera::FrameBufferAllocator> allocator_;
    libcamera::Stream* stream_ = nullptr;
    std::mutex frameMutex_;
    std::condition_variable frameCondition_;
    std::string outputFilename_;
    bool frameCaptured_ = false;
    bool frameSaved_ = false;
};

struct CameraSessionHandle {
    CameraSession session;
};

CameraSessionHandle* camera_session_create() {
    return new CameraSessionHandle();
}

void camera_session_destroy(CameraSessionHandle* session) {
    delete session;
}

int camera_session_initialize(CameraSessionHandle* session) {
    return session != nullptr && session->session.initialize() ? 1 : 0;
}

int camera_session_open(CameraSessionHandle* session) {
    return session != nullptr && session->session.open() ? 1 : 0;
}

int camera_session_take_photo(CameraSessionHandle* session, int photoIndex) {
    return session != nullptr && session->session.takePhoto(photoIndex) ? 1 : 0;
}

void camera_session_close(CameraSessionHandle* session) {
    if (session != nullptr) {
        session->session.close();
    }
}
